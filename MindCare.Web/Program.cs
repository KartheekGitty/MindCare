using System.Threading.RateLimiting;
using FluentValidation;
using Hangfire;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using MindCare.Application.Interfaces;
using MindCare.Application.Services;
using MindCare.Application.Validators;
using MindCare.Domain.Enums;
using MindCare.Infrastructure.Data;
using MindCare.Infrastructure.Jobs;
using MindCare.Infrastructure.Security;
using MindCare.Infrastructure.Services;
using MindCare.Web.Components;
using MindCare.Web.Hubs;
using MindCare.Web.Security;
using MindCare.Web.Services;

var builder = WebApplication.CreateBuilder(args);

// 1. Encryption Key Configuration (use strong secret via configuration/env in non-Development)
var encryptionKey = builder.Configuration["MindCare:EncryptionKey"];
if (!builder.Environment.IsDevelopment() && string.IsNullOrWhiteSpace(encryptionKey))
{
    throw new InvalidOperationException(
        "Set MindCare__EncryptionKey before starting MindCare outside Development.");
}
AesEncryptionConverter.ConfigureKey(encryptionKey);

// 2. Blazor Server UI & SignalR
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();
builder.Services.AddSignalR();
builder.Services.AddHttpContextAccessor();

// 3. Database Context & Background Jobs (SQL Server)
var appDataPath = Path.Combine(builder.Environment.ContentRootPath, "App_Data");
Directory.CreateDirectory(appDataPath);

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?.Replace("|DataDirectory|", appDataPath);

builder.Services.AddScoped<ICurrentUserService, HttpContextCurrentUserService>();
builder.Services.AddScoped<AuditSaveChangesInterceptor>();

if (string.IsNullOrWhiteSpace(connectionString))
    throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

builder.Services.AddDbContext<ApplicationDbContext>((sp, options) =>
    options.UseSqlServer(connectionString)
           .AddInterceptors(sp.GetRequiredService<AuditSaveChangesInterceptor>()));

bool enableHangfire = builder.Configuration.GetValue("MindCare:EnableHangfire", true);
if (enableHangfire)
{
    builder.Services.AddHangfire(cfg => cfg.UseSqlServerStorage(connectionString));
    builder.Services.AddHangfireServer();
}

// 5. ASP.NET Core Identity & Role-Based Policies
builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
{
    options.Password.RequireDigit = true;
    options.Password.RequiredLength = 8;
    options.SignIn.RequireConfirmedAccount = false;
    options.Lockout.MaxFailedAccessAttempts = 5;
})
.AddEntityFrameworkStores<ApplicationDbContext>()
.AddDefaultTokenProviders();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/account/login";
    options.AccessDeniedPath = "/account/login";
    options.SlidingExpiration = true;
});

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("AdminOnly", p => p.RequireRole(nameof(UserRole.Admin)));
    options.AddPolicy("ClinicalAccess", p => p.RequireRole(nameof(UserRole.Counselor), nameof(UserRole.Admin)));
    options.AddPolicy("TeacherOrAdmin", p => p.RequireRole(nameof(UserRole.Teacher), nameof(UserRole.Admin)));
    options.AddPolicy("StaffOrClinical", p => p.RequireRole(nameof(UserRole.Admin), nameof(UserRole.Counselor), nameof(UserRole.Teacher)));
    options.AddPolicy("GuardianAccess", p => p.RequireRole(nameof(UserRole.Guardian)));
    options.AddPolicy("ChildAccess", p => p.RequireRole(nameof(UserRole.Child)));
});

// 6. Application & Infrastructure Dependency Injection
builder.Services.AddValidatorsFromAssemblyContaining<CreateSchoolDtoValidator>();
builder.Services.AddScoped<IApplicationDbContext>(sp => sp.GetRequiredService<ApplicationDbContext>());
builder.Services.AddScoped<IConsentService, ConsentService>();
builder.Services.AddScoped<ISchoolManagementService, SchoolManagementService>();
builder.Services.AddScoped<IScoringService, ScoringService>();
builder.Services.AddScoped<IRiskEngine, RiskEngine>();
builder.Services.AddScoped<IAssessmentService, AssessmentService>();
builder.Services.AddScoped<IMoodCheckinService, MoodCheckinService>();
builder.Services.AddScoped<IAlertAndInterventionService, AlertAndInterventionService>();
builder.Services.AddScoped<IDashboardService, DashboardService>();
builder.Services.AddScoped<IAuditService, AuditService>();

builder.Services.AddSingleton<AlertCircuitBus>();
builder.Services.AddScoped<IAlertNotifier, SignalRAlertNotifier>();
builder.Services.AddScoped<IEmailSender, DevEmailSender>();
builder.Services.AddScoped<ISmsSender, DevSmsSender>();
builder.Services.AddScoped<IReportExportService, ReportExportService>();
builder.Services.AddScoped<ReminderJobs>();

// 7. Localization & Rate Limiting (SharedResource already lives under MindCare.Web.Resources)
builder.Services.AddLocalization();

builder.Services.AddRateLimiter(options =>
{
    options.AddFixedWindowLimiter("StrictPolicy", opt =>
    {
        opt.Window = TimeSpan.FromMinutes(1);
        opt.PermitLimit = 30;
        opt.QueueLimit = 2;
    });
});

var app = builder.Build();

// 8. Run Migrations & Seed Database on Startup
await DbInitializer.SeedAsync(app.Services, app.Environment.IsDevelopment());

// 9. HTTP Request Pipeline
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

var supportedCultures = new[] { "en", "hi", "pa" };
var localizationOptions = new RequestLocalizationOptions()
    .SetDefaultCulture("en")
    .AddSupportedCultures(supportedCultures)
    .AddSupportedUICultures(supportedCultures);
localizationOptions.RequestCultureProviders.Insert(0, new CookieRequestCultureProvider());
app.UseRequestLocalization(localizationOptions);

app.UseRateLimiter();

app.Use(async (context, next) =>
{
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["X-Frame-Options"] = "DENY";
    context.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    await next();
});

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseAntiforgery();

app.UseAuthentication();
app.UseAuthorization();

// 10. Authenticated Anonymized Report Export Endpoints (PDF & Excel)
app.MapGet("/api/reports/school/{schoolId:guid}/{format}", async (
    Guid schoolId,
    string format,
    IDashboardService dashboard,
    IReportExportService exporter) =>
{
    var trend = await dashboard.GetAnonymizedSchoolTrendAsync(schoolId);
    var safeName = trend.GroupName.Replace(" ", "_");

    return format.Equals("pdf", StringComparison.OrdinalIgnoreCase)
        ? Results.File(exporter.ExportTrendToPdf(trend), "application/pdf", $"{safeName}_Trend.pdf")
        : Results.File(exporter.ExportTrendToExcel(trend),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"{safeName}_Trend.xlsx");
}).RequireAuthorization("StaffOrClinical");

app.MapGet("/api/reports/class/{classId:guid}/{format}", async (
    Guid classId,
    string format,
    IDashboardService dashboard,
    IReportExportService exporter) =>
{
    var trend = await dashboard.GetAnonymizedClassTrendAsync(classId);
    var safeName = trend.GroupName.Replace(" ", "_");

    return format.Equals("pdf", StringComparison.OrdinalIgnoreCase)
        ? Results.File(exporter.ExportTrendToPdf(trend), "application/pdf", $"{safeName}_Trend.pdf")
        : Results.File(exporter.ExportTrendToExcel(trend),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"{safeName}_Trend.xlsx");
}).RequireAuthorization("StaffOrClinical");

// 11. Culture Switch & POST-only Logout Endpoints
app.MapGet("/culture/set", (string culture, string? returnUrl, HttpContext httpContext) =>
{
    var chosen = supportedCultures.Contains(culture) ? culture : "en";
    httpContext.Response.Cookies.Append(
        CookieRequestCultureProvider.DefaultCookieName,
        CookieRequestCultureProvider.MakeCookieValue(new RequestCulture(chosen)),
        new CookieOptions { Expires = DateTimeOffset.UtcNow.AddYears(1), IsEssential = true });

    var safeReturn = !string.IsNullOrWhiteSpace(returnUrl) && returnUrl.StartsWith('/') && !returnUrl.StartsWith("//")
        ? returnUrl
        : "/";
    return Results.Redirect(safeReturn);
});

app.MapPost("/account/logout", async (SignInManager<ApplicationUser> signInManager) =>
{
    await signInManager.SignOutAsync();
    return Results.Redirect("/account/login");
}).RequireAuthorization();

if (app.Environment.IsDevelopment())
{
    async Task<IResult> SwitchDemoRoleAsync(
        string email,
        string destination,
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager)
    {
        var user = await userManager.FindByEmailAsync(email);
        if (user is null)
            return Results.Redirect("/account/login");

        await signInManager.SignOutAsync();
        await signInManager.SignInAsync(user, isPersistent: false);
        return Results.Redirect(destination);
    }

    app.MapGet("/parent", (UserManager<ApplicationUser> um, SignInManager<ApplicationUser> sm) =>
        SwitchDemoRoleAsync("parent@mindcare.local", "/consent", um, sm));

    app.MapGet("/student", (UserManager<ApplicationUser> um, SignInManager<ApplicationUser> sm) =>
        SwitchDemoRoleAsync("student@mindcare.local", "/", um, sm));

    app.MapGet("/teacher", (UserManager<ApplicationUser> um, SignInManager<ApplicationUser> sm) =>
        SwitchDemoRoleAsync("teacher@mindcare.local", "/teacher/roster", um, sm));

    app.MapGet("/counselor", (UserManager<ApplicationUser> um, SignInManager<ApplicationUser> sm) =>
        SwitchDemoRoleAsync("counselor@mindcare.local", "/counselor/alerts", um, sm));

    app.MapGet("/admin", (UserManager<ApplicationUser> um, SignInManager<ApplicationUser> sm) =>
        SwitchDemoRoleAsync("admin@mindcare.local", "/admin/accounts", um, sm));
}

// 12. SignalR Hub & Hangfire Dashboard (Admin-only)
app.MapHub<AlertHub>("/hubs/alerts");

if (enableHangfire)
{
    app.UseHangfireDashboard("/hangfire", new DashboardOptions
    {
        Authorization = [new HangfireAdminAuthorizationFilter()]
    });

    RecurringJob.AddOrUpdate<ReminderJobs>(
        "weekly-assessments",
        j => j.SendScheduledAssessmentRemindersAsync(),
        Cron.Weekly);

    RecurringJob.AddOrUpdate<ReminderJobs>(
        "daily-followups",
        j => j.SendInterventionFollowUpRemindersAsync(),
        Cron.Daily);
}

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();

public partial class Program { }

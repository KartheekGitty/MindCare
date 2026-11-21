using Hangfire;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MindCare.Application.Interfaces;
using MindCare.Application.Services;
using MindCare.Domain.Enums;
using MindCare.Infrastructure.Data;
using MindCare.Infrastructure.Jobs;
using MindCare.Infrastructure.Services;
using MindCare.Web.Components;
using MindCare.Web.Hubs;
using MindCare.Web.Services;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

// 1. Blazor Server UI & SignalR
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();
builder.Services.AddSignalR();

// 2. Database Context (SQL Server)
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connectionString));

// 3. Hangfire Background Jobs
builder.Services.AddHangfire(cfg => cfg.UseSqlServerStorage(connectionString));
builder.Services.AddHangfireServer();

// 4. ASP.NET Core Identity with Roles
builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
{
    options.Password.RequireDigit = true;
    options.Password.RequiredLength = 8;
    options.SignIn.RequireConfirmedAccount = false;
})
.AddEntityFrameworkStores<ApplicationDbContext>()
.AddDefaultTokenProviders();

// 5. Application & Infrastructure Services (Dependency Injection)
builder.Services.AddScoped<IApplicationDbContext>(sp => sp.GetRequiredService<ApplicationDbContext>());
builder.Services.AddScoped<IConsentService, ConsentService>();
builder.Services.AddScoped<ISchoolManagementService, SchoolManagementService>();
builder.Services.AddScoped<IScoringService, ScoringService>();
builder.Services.AddScoped<IAssessmentService, AssessmentService>();
builder.Services.AddScoped<IMoodCheckinService, MoodCheckinService>();
builder.Services.AddScoped<IRiskEngine, RiskEngine>();
builder.Services.AddScoped<IEmailSender, DevEmailSender>();
builder.Services.AddScoped<ISmsSender, DevSmsSender>();
builder.Services.AddScoped<IAlertNotifier, SignalRAlertNotifier>();
builder.Services.AddScoped<IAlertAndInterventionService, AlertAndInterventionService>();
builder.Services.AddScoped<ReminderJobs>();
builder.Services.AddScoped<AuditSaveChangesInterceptor>();
builder.Services.AddDbContext<ApplicationDbContext>((sp, options) =>
    options.UseSqlServer(connectionString)
           .AddInterceptors(sp.GetRequiredService<AuditSaveChangesInterceptor>()));
builder.Services.AddScoped<IDashboardService, DashboardService>();
builder.Services.AddScoped<IReportExportService, ReportExportService>();
// Localization (English, Hindi, Punjabi)
builder.Services.AddLocalization(options => options.ResourcesPath = "Resources");

// Rate Limiting (OWASP brute-force & abuse protection)
builder.Services.AddRateLimiter(options =>
{
    options.AddFixedWindowLimiter("StrictPolicy", opt =>
    {
        opt.Window = TimeSpan.FromMinutes(1);
        opt.PermitLimit = 30;
        opt.QueueLimit = 2;
    });
});
// 6. Role-Based Authorization Policies
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("AdminOnly", p => p.RequireRole(nameof(UserRole.Admin)));
    options.AddPolicy("ClinicalAccess", p => p.RequireRole(nameof(UserRole.Counselor), nameof(UserRole.Admin)));
    options.AddPolicy("TeacherStatusOnly", p => p.RequireRole(nameof(UserRole.Teacher)));
    options.AddPolicy("GuardianAccess", p => p.RequireRole(nameof(UserRole.Guardian)));
    options.AddPolicy("ChildAccess", p => p.RequireRole(nameof(UserRole.Child)));
});

var app = builder.Build();

// 7. Run Migrations & Seed Database on Startup
await DbInitializer.SeedAsync(app.Services);

// 8. HTTP Request Pipeline
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}
var supportedCultures = new[] { "en", "hi", "pa" };
app.UseRequestLocalization(new RequestLocalizationOptions()
    .SetDefaultCulture("en")
    .AddSupportedCultures(supportedCultures)
    .AddSupportedUICultures(supportedCultures));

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

// Anonymized Report Export Endpoints (PDF & Excel)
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
});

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
});

// 9. SignalR Hub, Hangfire Dashboard & Recurring Jobs
app.MapHub<AlertHub>("/hubs/alerts");
app.UseHangfireDashboard("/hangfire");

RecurringJob.AddOrUpdate<ReminderJobs>(
    "weekly-assessments",
    j => j.SendScheduledAssessmentRemindersAsync(),
    Cron.Weekly);

RecurringJob.AddOrUpdate<ReminderJobs>(
    "daily-followups",
    j => j.SendInterventionFollowUpRemindersAsync(),
    Cron.Daily);

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MindCare.Application.Interfaces;
using MindCare.Application.Services;
using MindCare.Domain.Enums;
using MindCare.Infrastructure.Data;
using MindCare.Web.Components;

var builder = WebApplication.CreateBuilder(args);

// 1. Blazor Server UI
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

// 2. Database Context (SQL Server)
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connectionString));

// 3. ASP.NET Core Identity with Roles
builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
{
    options.Password.RequireDigit = true;
    options.Password.RequiredLength = 8;
    options.SignIn.RequireConfirmedAccount = false;
})
.AddEntityFrameworkStores<ApplicationDbContext>()
.AddDefaultTokenProviders();

// 4. Application Services (Dependency Injection)
builder.Services.AddScoped<IApplicationDbContext>(sp => sp.GetRequiredService<ApplicationDbContext>());
builder.Services.AddScoped<IConsentService, ConsentService>();
builder.Services.AddScoped<ISchoolManagementService, SchoolManagementService>();
builder.Services.AddScoped<IScoringService, ScoringService>();
builder.Services.AddScoped<IAssessmentService, AssessmentService>();
builder.Services.AddScoped<IMoodCheckinService, MoodCheckinService>();
builder.Services.AddScoped<IRiskEngine, RiskEngine>();

// 5. Role-Based Authorization Policies
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("AdminOnly", p => p.RequireRole(nameof(UserRole.Admin)));
    options.AddPolicy("ClinicalAccess", p => p.RequireRole(nameof(UserRole.Counselor), nameof(UserRole.Admin)));
    options.AddPolicy("TeacherStatusOnly", p => p.RequireRole(nameof(UserRole.Teacher)));
    options.AddPolicy("GuardianAccess", p => p.RequireRole(nameof(UserRole.Guardian)));
    options.AddPolicy("ChildAccess", p => p.RequireRole(nameof(UserRole.Child)));
});

var app = builder.Build();

// 6. Run Migrations & Seed Database on Startup
await DbInitializer.SeedAsync(app.Services);

// 7. HTTP Request Pipeline
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseAntiforgery();

app.UseAuthentication();
app.UseAuthorization();

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
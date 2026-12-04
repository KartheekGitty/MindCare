using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using MindCare.Domain.Enums;
using MindCare.Web.Components.Pages;
using MindCare.Web.Hubs;

namespace MindCare.Tests;

public class AuthorizationTests
{
    private static IAuthorizationService BuildAuthorizationService()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddAuthorizationCore(options =>
        {
            options.AddPolicy("AdminOnly", p => p.RequireRole(nameof(UserRole.Admin)));
            options.AddPolicy("ClinicalAccess", p => p.RequireRole(nameof(UserRole.Counselor), nameof(UserRole.Admin)));
            options.AddPolicy("TeacherOrAdmin", p => p.RequireRole(nameof(UserRole.Teacher), nameof(UserRole.Admin)));
            options.AddPolicy("StaffOrClinical", p => p.RequireRole(nameof(UserRole.Admin), nameof(UserRole.Counselor), nameof(UserRole.Teacher)));
            options.AddPolicy("GuardianAccess", p => p.RequireRole(nameof(UserRole.Guardian)));
            options.AddPolicy("ChildAccess", p => p.RequireRole(nameof(UserRole.Child)));
        });
        return services.BuildServiceProvider().GetRequiredService<IAuthorizationService>();
    }

    private static ClaimsPrincipal CreateUser(params UserRole[] roles)
    {
        var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, "test-user") };
        claims.AddRange(roles.Select(r => new Claim(ClaimTypes.Role, r.ToString())));
        return new ClaimsPrincipal(new ClaimsIdentity(claims, "TestAuth"));
    }

    [Theory]
    [InlineData(UserRole.Admin, "AdminOnly", true)]
    [InlineData(UserRole.Counselor, "AdminOnly", false)]
    [InlineData(UserRole.Teacher, "AdminOnly", false)]
    [InlineData(UserRole.Counselor, "ClinicalAccess", true)]
    [InlineData(UserRole.Admin, "ClinicalAccess", true)]
    [InlineData(UserRole.Teacher, "ClinicalAccess", false)]
    [InlineData(UserRole.Guardian, "ClinicalAccess", false)]
    [InlineData(UserRole.Child, "ClinicalAccess", false)]
    [InlineData(UserRole.Teacher, "TeacherOrAdmin", true)]
    [InlineData(UserRole.Child, "TeacherOrAdmin", false)]
    [InlineData(UserRole.Teacher, "StaffOrClinical", true)]
    [InlineData(UserRole.Guardian, "StaffOrClinical", false)]
    public async Task RolePolicies_EnforceLeastPrivilege(UserRole role, string policy, bool expectedAllowed)
    {
        var authService = BuildAuthorizationService();
        var user = CreateUser(role);

        var result = await authService.AuthorizeAsync(user, policy);
        Assert.Equal(expectedAllowed, result.Succeeded);
    }

    [Theory]
    [InlineData(typeof(AlertHub), "ClinicalAccess")]
    [InlineData(typeof(CounselorAlerts), "ClinicalAccess")]
    [InlineData(typeof(TeacherRoster), "TeacherOrAdmin")]
    [InlineData(typeof(AnonymizedDashboard), "StaffOrClinical")]
    [InlineData(typeof(AdminAccounts), "AdminOnly")]
    [InlineData(typeof(AuditLogs), "AdminOnly")]
    public void ProtectedComponentsAndHubs_DeclareExpectedAuthorizePolicy(Type componentType, string expectedPolicy)
    {
        var attr = componentType.GetCustomAttribute<AuthorizeAttribute>();
        Assert.NotNull(attr);
        Assert.Equal(expectedPolicy, attr!.Policy);
    }

    [Theory]
    [InlineData(typeof(Consent))]
    [InlineData(typeof(Screenings))]
    [InlineData(typeof(ChildProgress))]
    [InlineData(typeof(ChangePassword))]
    public void AuthenticatedPages_DeclareAuthorizeAttribute(Type pageType)
    {
        var attr = pageType.GetCustomAttribute<AuthorizeAttribute>();
        Assert.NotNull(attr);
    }
}

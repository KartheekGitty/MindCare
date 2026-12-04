using Hangfire.Dashboard;
using MindCare.Domain.Enums;

namespace MindCare.Web.Security;

public class HangfireAdminAuthorizationFilter : IDashboardAuthorizationFilter
{
    public bool Authorize(DashboardContext context)
    {
        var httpContext = context.GetHttpContext();
        return httpContext.User.Identity?.IsAuthenticated == true
            && httpContext.User.IsInRole(nameof(UserRole.Admin));
    }
}

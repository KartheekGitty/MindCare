using Microsoft.AspNetCore.Identity;

namespace MindCare.Infrastructure.Data;

public class ApplicationUser : IdentityUser
{
    public string FullName { get; set; } = string.Empty;
}
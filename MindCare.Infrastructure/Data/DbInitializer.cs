using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MindCare.Domain.Entities;
using MindCare.Domain.Enums;

namespace MindCare.Infrastructure.Data;

public static class DbInitializer
{
    public static async Task SeedAsync(IServiceProvider serviceProvider)
    {
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();

        // 1. Apply any pending migrations automatically on startup
        await context.Database.MigrateAsync();

        // 2. Seed the 5 Roles
        foreach (var roleName in Enum.GetNames<UserRole>())
        {
            if (!await roleManager.RoleExistsAsync(roleName))
            {
                await roleManager.CreateAsync(new IdentityRole(roleName));
            }
        }

        // 3. Seed Default Admin User
        const string adminEmail = "admin@mindcare.local";
        if (await userManager.FindByEmailAsync(adminEmail) == null)
        {
            var admin = new ApplicationUser
            {
                UserName = adminEmail,
                Email = adminEmail,
                FullName = "System Administrator",
                EmailConfirmed = true
            };

            var result = await userManager.CreateAsync(admin, "Admin@123!");
            if (result.Succeeded)
            {
                await userManager.AddToRoleAsync(admin, nameof(UserRole.Admin));
            }
        }

        // 4. Seed 1 School, 3 Classes, and 20 Synthetic Children
        if (!await context.Schools.AnyAsync())
        {
            var school = new School
            {
                Name = "Sunrise Public School",
                City = "Hyderabad"
            };

            var class4 = new Classroom { Name = "Grade 4-A", School = school };
            var class7 = new Classroom { Name = "Grade 7-B", School = school };
            var class10 = new Classroom { Name = "Grade 10-A", School = school };

            context.Schools.Add(school);
            context.Classes.AddRange(class4, class7, class10);

            var fakeNames = new[]
            {
                "Aarav Sharma", "Diya Patel", "Rohan Verma", "Ananya Reddy", "Kabir Singh",
                "Meera Nair", "Vihaan Joshi", "Ishita Gupta", "Arjun Mehta", "Saanvi Rao",
                "Reyansh Kumar", "Aditi Iyer", "Vivaan Malhotra", "Kavya Das", "Aditya Kapoor",
                "Riya Chatterjee", "Sai Kiran", "Neha Kulkarni", "Devansh Mishra", "Pooja Menon"
            };

            var genders = new[] { "Male", "Female" };
            var classes = new[] { class4, class7, class10 };
            var birthYears = new[] { 2017, 2014, 2011 }; // Ages ~9, ~12, ~15

            for (int i = 0; i < fakeNames.Length; i++)
            {
                int classIndex = i % 3;
                var child = new Child
                {
                    FullName = fakeNames[i],
                    Gender = genders[i % 2],
                    DateOfBirth = new DateOnly(birthYears[classIndex], (i % 12) + 1, (i % 28) + 1),
                    School = school,
                    Classroom = classes[classIndex]
                };
                context.Children.Add(child);
            }

            await context.SaveChangesAsync();
        }
    }
}
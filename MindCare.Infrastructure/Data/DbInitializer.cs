using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MindCare.Domain.Entities;
using MindCare.Domain.Enums;

namespace MindCare.Infrastructure.Data;

public static class DbInitializer
{
    public static async Task SeedAsync(IServiceProvider serviceProvider, bool isDevelopment)
    {
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var configuration = scope.ServiceProvider.GetRequiredService<IConfiguration>();

        if (context.Database.IsRelational())
            await context.Database.MigrateAsync();
        else
            await context.Database.EnsureCreatedAsync();

        // 1. Seed all 5 roles
        foreach (var roleName in Enum.GetNames<UserRole>())
        {
            if (!await roleManager.RoleExistsAsync(roleName))
                await roleManager.CreateAsync(new IdentityRole(roleName));
        }

        // 2. In Development, reset extra users and transient activity so every demo starts clean
        if (isDevelopment)
            await ResetDevelopmentBaselineAsync(context, userManager);

        // 3. Seed initial administrator with production password rotation guard
        await EnsureAdminUserAsync(userManager, configuration, isDevelopment);

        // 4. Seed school, classrooms, and synthetic students
        await SeedSchoolAndStudentsAsync(context);

        // 5. Seed Development demo accounts (Counselor, Teacher, linked Guardian & Student)
        if (isDevelopment)
            await SeedDevelopmentAccountsAsync(context, userManager);

        // 6. Seed screening questionnaires, risk rules, and crisis resources
        await SeedQuestionnairesAsync(context);
        await SeedRiskRulesAsync(context);
        await SeedResourcesAsync(context);
    }

    private static async Task ResetDevelopmentBaselineAsync(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager)
    {
        var defaultEmails = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "admin@mindcare.local",
            "counselor@mindcare.local",
            "teacher@mindcare.local",
            "parent@mindcare.local",
            "student@mindcare.local"
        };

        // Remove any transient test/demo data from earlier runs
        context.Interventions.RemoveRange(context.Interventions);
        context.Alerts.RemoveRange(context.Alerts);
        context.CaseNotes.RemoveRange(context.CaseNotes);
        context.Responses.RemoveRange(context.Responses);
        context.AssessmentScores.RemoveRange(context.AssessmentScores);
        context.Assessments.RemoveRange(context.Assessments);
        context.MoodCheckins.RemoveRange(context.MoodCheckins);
        context.Consents.RemoveRange(context.Consents);
        context.AuditLogs.RemoveRange(context.AuditLogs);
        await context.SaveChangesAsync();

        // Remove any extra non-default users and extra guardians
        var extraUsers = await userManager.Users
            .Where(u => u.Email == null || !defaultEmails.Contains(u.Email))
            .ToListAsync();

        var extraUserIds = extraUsers.Select(u => u.Id).ToHashSet();
        if (extraUserIds.Count > 0)
        {
            var linkedChildren = await context.Children
                .Where(c => c.UserId != null && extraUserIds.Contains(c.UserId))
                .ToListAsync();
            foreach (var child in linkedChildren)
                child.UserId = null;

            var extraGuardians = await context.Guardians
                .Where(g => g.UserId == null || extraUserIds.Contains(g.UserId))
                .ToListAsync();
            context.Guardians.RemoveRange(extraGuardians);
            await context.SaveChangesAsync();

            foreach (var user in extraUsers)
                await userManager.DeleteAsync(user);
        }
    }

    private static async Task EnsureAdminUserAsync(
        UserManager<ApplicationUser> userManager,
        IConfiguration configuration,
        bool isDevelopment)
    {
        const string adminEmail = "admin@mindcare.local";
        const string developmentAdminPassword = "Admin@123!";
        var configuredAdminPassword = configuration["MindCare:InitialAdminPassword"];
        var admin = await userManager.FindByEmailAsync(adminEmail);

        if (admin is null)
        {
            var adminPassword = configuredAdminPassword;
            if (string.IsNullOrWhiteSpace(adminPassword) && isDevelopment)
                adminPassword = developmentAdminPassword;
            if (string.IsNullOrWhiteSpace(adminPassword))
                throw new InvalidOperationException(
                    "Set MindCare__InitialAdminPassword before creating the first administrator outside Development.");

            admin = new ApplicationUser
            {
                UserName = adminEmail,
                Email = adminEmail,
                FullName = "System Administrator",
                EmailConfirmed = true
            };

            var createResult = await userManager.CreateAsync(admin, adminPassword);
            if (!createResult.Succeeded)
                throw new InvalidOperationException($"Could not create the initial administrator: {string.Join(" ", createResult.Errors.Select(e => e.Description))}");
        }
        else if (!isDevelopment && await userManager.CheckPasswordAsync(admin, developmentAdminPassword))
        {
            if (string.IsNullOrWhiteSpace(configuredAdminPassword))
                throw new InvalidOperationException(
                    "The development administrator password cannot be used outside Development. Set MindCare__InitialAdminPassword to rotate it.");

            var resetToken = await userManager.GeneratePasswordResetTokenAsync(admin);
            var resetResult = await userManager.ResetPasswordAsync(admin, resetToken, configuredAdminPassword);
            if (!resetResult.Succeeded)
                throw new InvalidOperationException($"Could not rotate the development administrator password: {string.Join(" ", resetResult.Errors.Select(e => e.Description))}");
        }

        if (!await userManager.IsInRoleAsync(admin, nameof(UserRole.Admin)))
        {
            var roleResult = await userManager.AddToRoleAsync(admin, nameof(UserRole.Admin));
            if (!roleResult.Succeeded)
                throw new InvalidOperationException($"Could not assign the administrator role: {string.Join(" ", roleResult.Errors.Select(e => e.Description))}");
        }
    }

    private static async Task SeedSchoolAndStudentsAsync(ApplicationDbContext context)
    {
        if (await context.Schools.AnyAsync())
            return;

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
            context.Children.Add(new Child
            {
                FullName = fakeNames[i],
                Gender = genders[i % 2],
                DateOfBirth = new DateOnly(birthYears[classIndex], (i % 12) + 1, (i % 28) + 1),
                School = school,
                Classroom = classes[classIndex]
            });
        }

        await context.SaveChangesAsync();
    }

    private static async Task SeedDevelopmentAccountsAsync(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager)
    {
        var demoAccounts = new[]
        {
            ("counselor@mindcare.local", "School Counselor", "Counselor@123!", nameof(UserRole.Counselor)),
            ("teacher@mindcare.local", "Class Teacher", "Teacher@123!", nameof(UserRole.Teacher)),
            ("parent@mindcare.local", "Parent Demo", "Parent@123!", nameof(UserRole.Guardian)),
            ("student@mindcare.local", "Student Demo", "Student@123!", nameof(UserRole.Child))
        };

        foreach (var (email, fullName, password, role) in demoAccounts)
        {
            var existingUser = await userManager.FindByEmailAsync(email);
            if (existingUser is null)
            {
                var demoUser = new ApplicationUser
                {
                    UserName = email,
                    Email = email,
                    FullName = fullName,
                    EmailConfirmed = true
                };

                var createResult = await userManager.CreateAsync(demoUser, password);
                if (createResult.Succeeded)
                    await userManager.AddToRoleAsync(demoUser, role);
            }
        }

        var demoGuardianUser = await userManager.FindByEmailAsync("parent@mindcare.local");
        var demoStudentUser = await userManager.FindByEmailAsync("student@mindcare.local");

        if (demoStudentUser is not null)
        {
            var children = await context.Children.ToListAsync();
            foreach (var child in children)
            {
                child.UserId = demoStudentUser.Id;
            }

            if (demoGuardianUser is not null)
            {
                var guardian = await context.Guardians.FirstOrDefaultAsync(g => g.UserId == demoGuardianUser.Id);
                if (guardian is null)
                {
                    guardian = new Guardian
                    {
                        UserId = demoGuardianUser.Id,
                        FullName = demoGuardianUser.FullName,
                        Email = demoGuardianUser.Email ?? "parent@mindcare.local"
                    };
                    context.Guardians.Add(guardian);
                }

                var linkedChildIds = await context.ChildGuardians
                    .Where(link => link.GuardianId == guardian.Id)
                    .Select(link => link.ChildId)
                    .ToListAsync();

                foreach (var child in children.Where(child => !linkedChildIds.Contains(child.Id)))
                {
                    context.ChildGuardians.Add(new ChildGuardian
                    {
                        ChildId = child.Id,
                        GuardianId = guardian.Id,
                        Relationship = "Parent"
                    });
                }
            }

            await context.SaveChangesAsync();
        }
    }

    private static async Task SeedQuestionnairesAsync(ApplicationDbContext context)
    {
        if (await context.Questionnaires.AnyAsync())
            return;

        static List<QuestionOption> SdqOptions() =>
        [
            new() { Label = "Not True", ScoreValue = 0 },
            new() { Label = "Somewhat True", ScoreValue = 1 },
            new() { Label = "Certainly True", ScoreValue = 2 }
        ];

        static List<QuestionOption> PhqOptions() =>
        [
            new() { Label = "Not at all", ScoreValue = 0 },
            new() { Label = "Several days", ScoreValue = 1 },
            new() { Label = "More than half the days", ScoreValue = 2 },
            new() { Label = "Nearly every day", ScoreValue = 3 }
        ];

        foreach (var respondent in new[] { RespondentType.Child, RespondentType.Parent, RespondentType.Teacher })
        {
            context.Questionnaires.Add(new Questionnaire
            {
                Code = $"SDQ-{respondent}",
                Title = $"Strengths & Difficulties Screening ({respondent} Report)",
                TargetRespondent = respondent,
                LicensingNote = "Paraphrased placeholder items. Verify Youthinmind SDQ licensing before production.",
                Questions =
                [
                    new() { OrderIndex = 1, Domain = "Emotional", Text = "Often feels worried or unhappy.", Options = SdqOptions() },
                    new() { OrderIndex = 2, Domain = "Conduct", Text = "Frequently loses temper or argues with adults.", Options = SdqOptions() },
                    new() { OrderIndex = 3, Domain = "Hyperactivity", Text = "Restless or struggles to stay focused on tasks.", Options = SdqOptions() },
                    new() { OrderIndex = 4, Domain = "Prosocial", Text = "Generally kind and helpful to others.", IsReverseScored = true, Options = SdqOptions() }
                ]
            });
        }

        context.Questionnaires.Add(new Questionnaire
        {
            Code = "PHQ-A",
            Title = "Adolescent Mood & Depression Screening (PHQ-A Structure)",
            TargetRespondent = RespondentType.Child,
            LicensingNote = "Paraphrased placeholder items. Verify PHQ-A clinical usage terms.",
            Questions =
            [
                new() { OrderIndex = 1, Domain = "Mood", Text = "Little interest or pleasure in doing things.", Options = PhqOptions() },
                new() { OrderIndex = 2, Domain = "Mood", Text = "Feeling down, sad, or hopeless.", Options = PhqOptions() },
                new() { OrderIndex = 3, Domain = "SleepEnergy", Text = "Trouble falling asleep, staying asleep, or sleeping too much.", Options = PhqOptions() },
                new() { OrderIndex = 4, Domain = "SelfHarm", Text = "Thoughts of hurting yourself or feeling better off not being here.", IsSelfHarmIndicator = true, Options = PhqOptions() }
            ]
        });

        context.Questionnaires.Add(new Questionnaire
        {
            Code = "PSC-17",
            Title = "Pediatric Symptom Checklist (PSC-17 Structure)",
            TargetRespondent = RespondentType.Parent,
            LicensingNote = "Paraphrased placeholder items. Verify MGH PSC-17 licensing.",
            Questions =
            [
                new() { OrderIndex = 1, Domain = "Internalizing", Text = "Seems sad, unhappy, or worries a lot.", Options = SdqOptions() },
                new() { OrderIndex = 2, Domain = "Attention", Text = "Has trouble concentrating or daydreams too much.", Options = SdqOptions() },
                new() { OrderIndex = 3, Domain = "Externalizing", Text = "Fights with others or does not listen to rules.", Options = SdqOptions() }
            ]
        });

        context.Questionnaires.Add(new Questionnaire
        {
            Code = "SCARED",
            Title = "Child Anxiety Screening (SCARED Structure)",
            TargetRespondent = RespondentType.Child,
            LicensingNote = "Paraphrased placeholder items. Verify University of Pittsburgh SCARED licensing.",
            Questions =
            [
                new() { OrderIndex = 1, Domain = "Panic", Text = "When frightened, heart beats fast or feels dizzy.", Options = SdqOptions() },
                new() { OrderIndex = 2, Domain = "GeneralizedAnxiety", Text = "Worries about how well things will go in the future.", Options = SdqOptions() },
                new() { OrderIndex = 3, Domain = "SocialAnxiety", Text = "Feels nervous around people they do not know well.", Options = SdqOptions() }
            ]
        });

        await context.SaveChangesAsync();
    }

    private static async Task SeedRiskRulesAsync(ApplicationDbContext context)
    {
        if (await context.RiskRules.AnyAsync())
            return;

        context.RiskRules.AddRange(
            new RiskRule { QuestionnaireCode = "PHQ-A", RuleName = "PHQ-A High Risk Cutoff", ThresholdValue = 6, ResultingRiskLevel = RiskLevel.High, ClinicalValidationNote = "TO BE VALIDATED BY A CLINICIAN" },
            new RiskRule { QuestionnaireCode = "SDQ-Child", RuleName = "SDQ Child High Risk Cutoff", ThresholdValue = 5, ResultingRiskLevel = RiskLevel.High, ClinicalValidationNote = "TO BE VALIDATED BY A CLINICIAN" },
            new RiskRule { QuestionnaireCode = "SDQ-Parent", RuleName = "SDQ Parent High Risk Cutoff", ThresholdValue = 5, ResultingRiskLevel = RiskLevel.High, ClinicalValidationNote = "TO BE VALIDATED BY A CLINICIAN" },
            new RiskRule { QuestionnaireCode = "SDQ-Teacher", RuleName = "SDQ Teacher High Risk Cutoff", ThresholdValue = 5, ResultingRiskLevel = RiskLevel.High, ClinicalValidationNote = "TO BE VALIDATED BY A CLINICIAN" },
            new RiskRule { QuestionnaireCode = "PSC-17", RuleName = "PSC-17 High Risk Cutoff", ThresholdValue = 4, ResultingRiskLevel = RiskLevel.High, ClinicalValidationNote = "TO BE VALIDATED BY A CLINICIAN" },
            new RiskRule { QuestionnaireCode = "SCARED", RuleName = "SCARED High Risk Cutoff", ThresholdValue = 4, ResultingRiskLevel = RiskLevel.High, ClinicalValidationNote = "TO BE VALIDATED BY A CLINICIAN" }
        );

        await context.SaveChangesAsync();
    }

    private static async Task SeedResourcesAsync(ApplicationDbContext context)
    {
        if (await context.ResourceItems.AnyAsync())
            return;

        context.ResourceItems.AddRange(
            new ResourceItem
            {
                Title = "Tele-MANAS (National Mental Health Helpline - India)",
                Category = "Helpline",
                TargetAudience = "All",
                Description = "24/7 free, confidential mental health support by the Government of India.",
                ContactNumber = "14416 / 1-800-891-4416",
                IsCrisisHelpline = true
            },
            new ResourceItem
            {
                Title = "CHILDLINE India",
                Category = "Helpline",
                TargetAudience = "Child",
                Description = "24/7 emergency helpline for children in distress.",
                ContactNumber = "1098",
                IsCrisisHelpline = true
            },
            new ResourceItem
            {
                Title = "Box Breathing for Calmness",
                Category = "CopingTip",
                TargetAudience = "Child",
                Description = "Breathe in for 4 seconds, hold for 4, breathe out for 4, hold for 4. Repeat 4 times.",
                IsCrisisHelpline = false
            },
            new ResourceItem
            {
                Title = "District Mental Health Programme (DMHP) — Child Guidance Clinic",
                Category = "Referral",
                TargetAudience = "Parent",
                Description = "Government district-level clinical referral pathway for specialist child and adolescent evaluation.",
                Url = "https://telemanas.mohfw.gov.in/",
                IsCrisisHelpline = false
            }
        );

        await context.SaveChangesAsync();
    }
}

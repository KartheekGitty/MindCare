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

        // 5. Seed Clinical Screening Questionnaires (Phase 3)
        await SeedQuestionnairesAsync(context);

        // 6. Seed Configurable Risk Rules (Phase 4)
        await SeedRiskRulesAsync(context);
    }

    private static async Task SeedQuestionnairesAsync(ApplicationDbContext context)
    {
        if (await context.Questionnaires.AnyAsync()) return;

        List<QuestionOption> SdqOptions() => new()
        {
            new() { Label = "Not True", ScoreValue = 0 },
            new() { Label = "Somewhat True", ScoreValue = 1 },
            new() { Label = "Certainly True", ScoreValue = 2 }
        };

        List<QuestionOption> PhqOptions() => new()
        {
            new() { Label = "Not at all", ScoreValue = 0 },
            new() { Label = "Several days", ScoreValue = 1 },
            new() { Label = "More than half the days", ScoreValue = 2 },
            new() { Label = "Nearly every day", ScoreValue = 3 }
        };

        // 1. SDQ (Child, Parent, Teacher versions - paraphrased placeholders)
        foreach (var respondent in new[] { RespondentType.Child, RespondentType.Parent, RespondentType.Teacher })
        {
            context.Questionnaires.Add(new Questionnaire
            {
                Code = $"SDQ-{respondent}",
                Title = $"Strengths & Difficulties Screening ({respondent} Report)",
                TargetRespondent = respondent,
                LicensingNote = "Paraphrased placeholder items. Verify Youthinmind SDQ licensing before production.",
                Questions = new List<Question>
                {
                    new() { OrderIndex = 1, Domain = "Emotional", Text = "Often feels worried or unhappy.", Options = SdqOptions() },
                    new() { OrderIndex = 2, Domain = "Conduct", Text = "Frequently loses temper or argues with adults.", Options = SdqOptions() },
                    new() { OrderIndex = 3, Domain = "Hyperactivity", Text = "Restless or struggles to stay focused on tasks.", Options = SdqOptions() },
                    new() { OrderIndex = 4, Domain = "Prosocial", Text = "Generally kind and helpful to others.", IsReverseScored = true, Options = SdqOptions() }
                }
            });
        }

        // 2. PHQ-A (Adolescent Depression Screening - includes Self-Harm flag)
        context.Questionnaires.Add(new Questionnaire
        {
            Code = "PHQ-A",
            Title = "Adolescent Mood & Depression Screening (PHQ-A Structure)",
            TargetRespondent = RespondentType.Child,
            LicensingNote = "Paraphrased placeholder items. Verify PHQ-A clinical usage terms.",
            Questions = new List<Question>
            {
                new() { OrderIndex = 1, Domain = "Mood", Text = "Little interest or pleasure in doing things.", Options = PhqOptions() },
                new() { OrderIndex = 2, Domain = "Mood", Text = "Feeling down, sad, or hopeless.", Options = PhqOptions() },
                new() { OrderIndex = 3, Domain = "SleepEnergy", Text = "Trouble falling asleep, staying asleep, or sleeping too much.", Options = PhqOptions() },
                new() { OrderIndex = 4, Domain = "SelfHarm", Text = "Thoughts of hurting yourself or feeling better off not being here.", IsSelfHarmIndicator = true, Options = PhqOptions() }
            }
        });

        // 3. PSC-17 (Pediatric Symptom Checklist - Parent)
        context.Questionnaires.Add(new Questionnaire
        {
            Code = "PSC-17",
            Title = "Pediatric Symptom Checklist (PSC-17 Structure)",
            TargetRespondent = RespondentType.Parent,
            LicensingNote = "Paraphrased placeholder items. Verify MGH PSC-17 licensing.",
            Questions = new List<Question>
            {
                new() { OrderIndex = 1, Domain = "Internalizing", Text = "Seems sad, unhappy, or worries a lot.", Options = SdqOptions() },
                new() { OrderIndex = 2, Domain = "Attention", Text = "Has trouble concentrating or daydreams too much.", Options = SdqOptions() },
                new() { OrderIndex = 3, Domain = "Externalizing", Text = "Fights with others or does not listen to rules.", Options = SdqOptions() }
            }
        });

        // 4. SCARED (Anxiety Screening - Child)
        context.Questionnaires.Add(new Questionnaire
        {
            Code = "SCARED",
            Title = "Child Anxiety Screening (SCARED Structure)",
            TargetRespondent = RespondentType.Child,
            LicensingNote = "Paraphrased placeholder items. Verify University of Pittsburgh SCARED licensing.",
            Questions = new List<Question>
            {
                new() { OrderIndex = 1, Domain = "Panic", Text = "When frightened, heart beats fast or feels dizzy.", Options = SdqOptions() },
                new() { OrderIndex = 2, Domain = "GeneralizedAnxiety", Text = "Worries about how well things will go in the future.", Options = SdqOptions() },
                new() { OrderIndex = 3, Domain = "SocialAnxiety", Text = "Feels nervous around people they do not know well.", Options = SdqOptions() }
            }
        });

        await context.SaveChangesAsync();
    }

    private static async Task SeedRiskRulesAsync(ApplicationDbContext context)
    {
        if (await context.RiskRules.AnyAsync()) return;

        context.RiskRules.AddRange(
            new RiskRule { QuestionnaireCode = "PHQ-A", RuleName = "PHQ-A High Risk Cutoff", ThresholdValue = 6, ResultingRiskLevel = RiskLevel.High, ClinicalValidationNote = "TO BE VALIDATED BY A CLINICIAN" },
            new RiskRule { QuestionnaireCode = "SDQ-Child", RuleName = "SDQ Child High Risk Cutoff", ThresholdValue = 5, ResultingRiskLevel = RiskLevel.High, ClinicalValidationNote = "TO BE VALIDATED BY A CLINICIAN" },
            new RiskRule { QuestionnaireCode = "SDQ-Parent", RuleName = "SDQ Parent High Risk Cutoff", ThresholdValue = 5, ResultingRiskLevel = RiskLevel.High, ClinicalValidationNote = "TO BE VALIDATED BY A CLINICIAN" },
            new RiskRule { QuestionnaireCode = "SDQ-Teacher", RuleName = "SDQ Teacher High Risk Cutoff", ThresholdValue = 5, ResultingRiskLevel = RiskLevel.High, ClinicalValidationNote = "TO BE VALIDATED BY A CLINICIAN" },
            new RiskRule { QuestionnaireCode = "PSC-17", RuleName = "PSC-17 High Risk Cutoff", ThresholdValue = 4, ResultingRiskLevel = RiskLevel.High, ClinicalValidationNote = "TO BE VALIDATED BY A CLINICIAN" },
            new RiskRule { QuestionnaireCode = "SCARED", RuleName = "SCARED High Risk Cutoff", ThresholdValue = 4, ResultingRiskLevel = RiskLevel.High, ClinicalValidationNote = "TO BE VALIDATED BY A CLINICIAN" }
        );

        if (await context.ResourceItems.AnyAsync()) return;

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
        }
    );

        await context.SaveChangesAsync();
    }
}
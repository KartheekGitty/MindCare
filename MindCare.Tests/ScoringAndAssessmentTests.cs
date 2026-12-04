using Microsoft.EntityFrameworkCore;
using MindCare.Application.DTOs;
using MindCare.Application.Interfaces;
using MindCare.Application.Services;
using MindCare.Domain.Entities;
using MindCare.Domain.Enums;
using MindCare.Infrastructure.Data;
using Moq;

namespace MindCare.Tests;

public class ScoringAndAssessmentTests
{
    private static ApplicationDbContext CreateInMemoryDb() =>
        new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);

    [Fact]
    public void CalculateScores_HandlesReverseScoringAndDomainTotals()
    {
        var q1 = new Question
        {
            Id = Guid.NewGuid(),
            Domain = "Emotional",
            IsReverseScored = false,
            Options = new List<QuestionOption> { new() { ScoreValue = 0 }, new() { ScoreValue = 2 } }
        };
        var q2 = new Question
        {
            Id = Guid.NewGuid(),
            Domain = "Prosocial",
            IsReverseScored = true,
            Options = new List<QuestionOption> { new() { ScoreValue = 0 }, new() { ScoreValue = 2 } }
        };

        var assessment = new Assessment
        {
            Responses = new List<Response>
            {
                new() { QuestionId = q1.Id, RawScoreValue = 2 },
                new() { QuestionId = q2.Id, RawScoreValue = 0 } // reverse-scored: (2+0)-0 = 2
            }
        };

        var sut = new ScoringService();
        var scores = sut.CalculateScores(assessment, new[] { q1, q2 });

        Assert.Equal(2, scores.First(s => s.Domain == "Emotional").Score);
        Assert.Equal(2, scores.First(s => s.Domain == "Prosocial").Score);
        Assert.Equal(4, scores.First(s => s.Domain == "Total").Score);
    }

    [Fact]
    public async Task SubmitAssessment_ThrowsInvalidOperation_WhenConsentIsMissing()
    {
        await using var db = CreateInMemoryDb();
        var school = new School { Name = "Test School", City = "Test City" };
        var classroom = new Classroom { Name = "Grade 8", School = school };
        var child = new Child
        {
            FullName = "Test Student",
            DateOfBirth = new DateOnly(2012, 1, 1),
            Gender = "Not specified",
            School = school,
            Classroom = classroom,
            UserId = "user-1"
        };
        db.Children.Add(child);
        await db.SaveChangesAsync();

        var consentService = new ConsentService(db);
        var scoringService = new ScoringService();
        var riskEngine = new RiskEngine(db);
        var alertService = new AlertAndInterventionService(db, Mock.Of<IAlertNotifier>(), Mock.Of<IEmailSender>(), Mock.Of<ISmsSender>());
        var sut = new AssessmentService(db, consentService, scoringService, riskEngine, alertService);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            sut.SubmitAssessmentAsync(child.Id, Guid.NewGuid(), RespondentType.Child, "user-1", new()));
    }

    [Fact]
    public async Task SubmitAssessment_WithActiveConsentAndSelfHarmItem_TriggersCriticalAlert()
    {
        await using var db = CreateInMemoryDb();
        var (child, _) = await SeedConsentedChildAsync(db);

        var optionYes = new QuestionOption { Label = "Several days", ScoreValue = 1 };
        var question = new Question
        {
            OrderIndex = 1,
            Domain = "SelfHarm",
            Text = "Thoughts of hurting yourself",
            IsSelfHarmIndicator = true,
            Options = new List<QuestionOption> { optionYes }
        };
        var questionnaire = new Questionnaire
        {
            Code = "PHQ-A",
            Title = "PHQ-A",
            TargetRespondent = RespondentType.Child,
            IsActive = true,
            Questions = new List<Question> { question }
        };
        db.Questionnaires.Add(questionnaire);
        await db.SaveChangesAsync();

        var notifier = new Mock<IAlertNotifier>();
        var alertService = new AlertAndInterventionService(db, notifier.Object, Mock.Of<IEmailSender>(), Mock.Of<ISmsSender>());
        var sut = new AssessmentService(db, new ConsentService(db), new ScoringService(), new RiskEngine(db), alertService);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            sut.SubmitAssessmentAsync(child.Id, questionnaire.Id, RespondentType.Child, child.UserId!, new()));
        Assert.Empty(db.Assessments);

        var otherChild = new Child
        {
            FullName = "Other Student",
            DateOfBirth = new DateOnly(2013, 1, 1),
            Gender = "Not specified",
            SchoolId = child.SchoolId,
            ClassId = child.ClassId,
            UserId = "other-student-user"
        };
        db.Children.Add(otherChild);
        await db.SaveChangesAsync();
        var answers = new List<SubmitResponseDto> { new(question.Id, optionYes.Id) };

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            sut.SubmitAssessmentAsync(otherChild.Id, questionnaire.Id, RespondentType.Child, child.UserId!, answers));

        var result = await sut.SubmitAssessmentAsync(
            child.Id,
            questionnaire.Id,
            RespondentType.Child,
            child.UserId!,
            answers);

        Assert.Equal(RiskLevel.Critical, result.RiskEvaluation.Level);
        Assert.NotNull(result.TriggeredAlert);
        Assert.True(result.TriggeredAlert!.IsUrgentSelfHarm);
        notifier.Verify(n => n.BroadcastToCounselorsAsync(It.IsAny<Alert>(), default), Times.Once);
    }

    [Fact]
    public async Task MoodCheckin_DecliningThreeEntries_TriggersModerateAlert()
    {
        await using var db = CreateInMemoryDb();
        var (child, _) = await SeedConsentedChildAsync(db);
        var alertService = new AlertAndInterventionService(db, Mock.Of<IAlertNotifier>(), Mock.Of<IEmailSender>(), Mock.Of<ISmsSender>());
        var sut = new MoodCheckinService(db, new ConsentService(db), new RiskEngine(db), alertService);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => sut.LogMoodAsync(child.Id, "other-student-user", 5));

        await sut.LogMoodAsync(child.Id, child.UserId!, 5);
        await Task.Delay(5);
        await sut.LogMoodAsync(child.Id, child.UserId!, 3);
        await Task.Delay(5);
        await sut.LogMoodAsync(child.Id, child.UserId!, 1);

        var alerts = await db.Alerts.Where(a => a.ChildId == child.Id).ToListAsync();
        Assert.Single(alerts);
        Assert.Equal(RiskLevel.Moderate, alerts[0].RiskLevel);
    }

    [Fact]
    public async Task TeacherRoster_ReflectsActiveAlertAsNeedsAttentionWithoutExposingDetails()
    {
        await using var db = CreateInMemoryDb();
        var (child, _) = await SeedConsentedChildAsync(db);
        var consentService = new ConsentService(db);
        var schoolService = new SchoolManagementService(db, consentService);

        var beforeAlert = await schoolService.GetTeacherClassRosterAsync(child.ClassId);
        Assert.Single(beforeAlert);
        Assert.True(beforeAlert[0].HasActiveConsent);
        Assert.False(beforeAlert[0].NeedsAttention);

        var alertService = new AlertAndInterventionService(db, Mock.Of<IAlertNotifier>(), Mock.Of<IEmailSender>(), Mock.Of<ISmsSender>());
        var alert = await alertService.TriggerAlertIfNeededAsync(child.Id, null, new RiskEvaluationResult(RiskLevel.High, new() { "Score >= cutoff" }));

        var duringAlert = await schoolService.GetTeacherClassRosterAsync(child.ClassId);
        Assert.True(duringAlert[0].NeedsAttention);

        await alertService.UpdateAlertStatusAsync(alert!.Id, AlertStatus.Resolved, "counselor-1");
        var afterResolve = await schoolService.GetTeacherClassRosterAsync(child.ClassId);
        Assert.False(afterResolve[0].NeedsAttention);
    }

    private static async Task<(Child Child, Guardian Guardian)> SeedConsentedChildAsync(ApplicationDbContext db)
    {
        var school = new School { Name = "Test School", City = "Test City" };
        var classroom = new Classroom { Name = "Grade 8", School = school };
        var child = new Child
        {
            FullName = "Test Student",
            DateOfBirth = new DateOnly(2012, 1, 1),
            Gender = "Female",
            School = school,
            Classroom = classroom,
            UserId = "student-user"
        };
        var guardian = new Guardian
        {
            FullName = "Test Guardian",
            Email = "guardian@example.test",
            UserId = "guardian-user"
        };

        db.AddRange(school, classroom, child, guardian);
        db.ChildGuardians.Add(new ChildGuardian { Child = child, Guardian = guardian, Relationship = "Parent" });
        await db.SaveChangesAsync();

        var consentService = new ConsentService(db);
        await consentService.GrantGuardianConsentAsync(guardian.UserId!, child.Id);
        await consentService.GrantChildAssentAsync(child.UserId!, child.Id);

        return (child, guardian);
    }
}

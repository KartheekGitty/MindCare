using FluentValidation;
using Microsoft.EntityFrameworkCore;
using MindCare.Application.DTOs;
using MindCare.Application.Interfaces;
using MindCare.Application.Services;
using MindCare.Domain.Entities;
using MindCare.Domain.Enums;
using MindCare.Infrastructure.Data;
using Moq;

namespace MindCare.Tests;

public class MultiInformantAndAuditTests
{
    private static ApplicationDbContext CreateDb() =>
        new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);

    [Fact]
    public async Task GetMultiInformantComparison_AlignsChildParentAndTeacherScoresByDomain()
    {
        await using var db = CreateDb();
        var child = new Child { FullName = "Student One" };
        db.Children.Add(child);

        var childAssessment = new Assessment { ChildId = child.Id, RespondentType = RespondentType.Child, CompletedOn = DateTime.UtcNow.AddDays(-1) };
        childAssessment.Scores.Add(new AssessmentScore { Domain = "Emotional", Score = 3 });
        childAssessment.Scores.Add(new AssessmentScore { Domain = "Total", Score = 6 });

        var parentAssessment = new Assessment { ChildId = child.Id, RespondentType = RespondentType.Parent, CompletedOn = DateTime.UtcNow };
        parentAssessment.Scores.Add(new AssessmentScore { Domain = "Emotional", Score = 4 });
        parentAssessment.Scores.Add(new AssessmentScore { Domain = "Conduct", Score = 2 });
        parentAssessment.Scores.Add(new AssessmentScore { Domain = "Total", Score = 6 });

        var teacherAssessment = new Assessment { ChildId = child.Id, RespondentType = RespondentType.Teacher, CompletedOn = DateTime.UtcNow };
        teacherAssessment.Scores.Add(new AssessmentScore { Domain = "Emotional", Score = 2 });
        teacherAssessment.Scores.Add(new AssessmentScore { Domain = "Total", Score = 2 });

        db.Assessments.AddRange(childAssessment, parentAssessment, teacherAssessment);
        await db.SaveChangesAsync();

        var sut = new DashboardService(db);
        var rows = await sut.GetMultiInformantComparisonAsync(child.Id);

        var emotional = rows.Single(r => r.Domain == "Emotional");
        Assert.Equal(3, emotional.ChildScore);
        Assert.Equal(4, emotional.ParentScore);
        Assert.Equal(2, emotional.TeacherScore);

        var conduct = rows.Single(r => r.Domain == "Conduct");
        Assert.Null(conduct.ChildScore);
        Assert.Equal(2, conduct.ParentScore);
        Assert.Null(conduct.TeacherScore);
    }

    [Fact]
    public async Task AuditService_LogsViewedEventsAndFiltersQuery()
    {
        await using var db = CreateDb();
        var currentUser = new Mock<ICurrentUserService>();
        currentUser.Setup(u => u.UserId).Returns("counselor-99");

        var sut = new AuditService(db, currentUser.Object);
        await sut.LogViewAsync("ChildProgress", "child-1", "Viewed chart");
        await sut.LogViewAsync("CaseNote", "child-2", "Viewed note");

        var onlyProgress = await sut.QueryLogsAsync(entityFilter: "ChildProgress", actionFilter: "Viewed");
        Assert.Single(onlyProgress);
        Assert.Equal("counselor-99", onlyProgress[0].UserId);
    }

    [Fact]
    public async Task AlertService_HighRisk_NotifiesLinkedGuardianAndUpdatesInterventionStatus()
    {
        await using var db = CreateDb();
        var school = new School { Name = "S1", City = "C1" };
        var cls = new Classroom { Name = "G5", School = school };
        var child = new Child { FullName = "Student", School = school, Classroom = cls };
        var guardian = new Guardian { FullName = "Parent", Email = "parent@test.local" };
        db.AddRange(school, cls, child, guardian);
        db.ChildGuardians.Add(new ChildGuardian { Child = child, Guardian = guardian, Relationship = "Parent" });
        await db.SaveChangesAsync();

        var email = new Mock<IEmailSender>();
        var sut = new AlertAndInterventionService(db, Mock.Of<IAlertNotifier>(), email.Object, Mock.Of<ISmsSender>());

        var alert = await sut.TriggerAlertIfNeededAsync(child.Id, null, new RiskEvaluationResult(RiskLevel.High, new() { "Cutoff reached" }));
        Assert.NotNull(alert);

        email.Verify(e => e.SendEmailAsync("parent@test.local", It.IsAny<string>(), It.IsAny<string>(), default), Times.Once);

        var intervention = await sut.AddInterventionAsync(alert!.Id, child.Id, InterventionType.ParentMeeting, "Meet parent", DateTime.UtcNow.AddDays(2), "counselor-1");
        Assert.Equal("Scheduled", intervention.Status);

        await sut.UpdateInterventionStatusAsync(intervention.Id, "Completed");
        var updated = await db.Interventions.FindAsync(intervention.Id);
        Assert.Equal("Completed", updated!.Status);
    }

    [Fact]
    public async Task SchoolManagementService_ValidatesInputDtosWithFluentValidation()
    {
        await using var db = CreateDb();
        var sut = new SchoolManagementService(db, new ConsentService(db));

        await Assert.ThrowsAsync<ValidationException>(() =>
            sut.CreateSchoolAsync(new CreateSchoolDto("", "")));

        await Assert.ThrowsAsync<ValidationException>(() =>
            sut.CreateChildAsync(new CreateChildDto("A", DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1)), "Female", Guid.NewGuid(), Guid.NewGuid())));
    }
}

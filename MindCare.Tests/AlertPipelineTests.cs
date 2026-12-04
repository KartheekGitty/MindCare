using Microsoft.EntityFrameworkCore;
using MindCare.Application.DTOs;
using MindCare.Application.Interfaces;
using MindCare.Application.Services;
using MindCare.Domain.Entities;
using MindCare.Domain.Enums;
using MindCare.Infrastructure.Data;
using Moq;

namespace MindCare.Tests;

public class AlertPipelineTests
{
    private static ApplicationDbContext CreateDb() =>
        new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);

    [Fact]
    public async Task TriggerAlert_CriticalRisk_SendsSignalREmailAndUrgentSms()
    {
        using var db = CreateDb();
        var notifier = new Mock<IAlertNotifier>();
        var email = new Mock<IEmailSender>();
        var sms = new Mock<ISmsSender>();

        var sut = new AlertAndInterventionService(db, notifier.Object, email.Object, sms.Object);
        var risk = new RiskEvaluationResult(RiskLevel.Critical, new() { "Self-harm indicator endorsed" });

        var alert = await sut.TriggerAlertIfNeededAsync(Guid.NewGuid(), null, risk);

        Assert.NotNull(alert);
        Assert.True(alert.IsUrgentSelfHarm);
        notifier.Verify(n => n.BroadcastToCounselorsAsync(It.IsAny<Alert>(), default), Times.Once);
        email.Verify(e => e.SendEmailAsync(It.IsAny<string>(), It.Is<string>(s => s.Contains("URGENT")), It.IsAny<string>(), default), Times.Once);
        sms.Verify(s => s.SendSmsAsync(It.IsAny<string>(), It.IsAny<string>(), default), Times.Once);
    }

    [Fact]
    public async Task GetVisibleCaseNotes_HidesConfidentialNotesFromOtherCounselors()
    {
        using var db = CreateDb();
        var sut = new AlertAndInterventionService(db, Mock.Of<IAlertNotifier>(), Mock.Of<IEmailSender>(), Mock.Of<ISmsSender>());
        var childId = Guid.NewGuid();

        await sut.AddCaseNoteAsync(childId, "counselor-A", "Private clinical note", isConfidential: true);
        await sut.AddCaseNoteAsync(childId, "counselor-A", "General update", isConfidential: false);

        var visibleToB = await sut.GetVisibleCaseNotesAsync(childId, "counselor-B", isAdmin: false);
        var visibleToA = await sut.GetVisibleCaseNotesAsync(childId, "counselor-A", isAdmin: false);
        var visibleToAdmin = await sut.GetVisibleCaseNotesAsync(childId, "admin-1", isAdmin: true);

        Assert.Single(visibleToB);
        Assert.Equal(2, visibleToA.Count);
        Assert.Equal(2, visibleToAdmin.Count);
    }
}

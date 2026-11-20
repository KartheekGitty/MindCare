using Microsoft.EntityFrameworkCore;
using MindCare.Application.Services;
using MindCare.Domain.Entities;
using MindCare.Domain.Enums;
using MindCare.Infrastructure.Data;

namespace MindCare.Tests;

public class ScoringAndAssessmentTests
{
    private static ApplicationDbContext CreateInMemoryDb()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new ApplicationDbContext(options);
    }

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
                new() { QuestionId = q1.Id, RawScoreValue = 2 }, // stays 2
                new() { QuestionId = q2.Id, RawScoreValue = 0 }  // reverse-scored: (2+0)-0 = 2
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
        using var db = CreateInMemoryDb();
        var consentService = new ConsentService(db);
        var scoringService = new ScoringService();
        var sut = new AssessmentService(db, consentService, scoringService);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            sut.SubmitAssessmentAsync(Guid.NewGuid(), Guid.NewGuid(), RespondentType.Child, "user-1", new()));
    }
}
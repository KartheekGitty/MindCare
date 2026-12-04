using Microsoft.EntityFrameworkCore;
using MindCare.Application.Interfaces;
using MindCare.Application.Services;
using MindCare.Domain.Entities;
using MindCare.Domain.Enums;
using MindCare.Infrastructure.Data;
using Moq;

namespace MindCare.Tests;

public class RiskEngineTests
{
    private static RiskEngine CreateEngine()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new RiskEngine(new ApplicationDbContext(options));
    }

    [Fact]
    public void Evaluate_SelfHarmEndorsed_ReturnsCriticalImmediately()
    {
        var sut = CreateEngine();
        var responses = new[] { (IsSelfHarm: true, ScoreValue: 1), (IsSelfHarm: false, ScoreValue: 0) };

        var result = sut.Evaluate(responses, totalScore: 1, highRiskCutoff: 10, new[] { 5, 5, 5 });

        Assert.Equal(RiskLevel.Critical, result.Level);
        Assert.Contains(result.TriggeredReasons, r => r.Contains("Self-harm"));
    }

    [Fact]
    public void Evaluate_TotalScoreAtOrAboveCutoff_ReturnsHigh()
    {
        var sut = CreateEngine();
        var responses = new[] { (IsSelfHarm: false, ScoreValue: 3) };

        var result = sut.Evaluate(responses, totalScore: 10, highRiskCutoff: 10, new[] { 4, 4, 4 });

        Assert.Equal(RiskLevel.High, result.Level);
    }

    [Fact]
    public void Evaluate_DecliningThreeDayMood_ReturnsModerate()
    {
        var sut = CreateEngine();
        var responses = new[] { (IsSelfHarm: false, ScoreValue: 1) };

        var result = sut.Evaluate(responses, totalScore: 2, highRiskCutoff: 10, new[] { 5, 3, 1 });

        Assert.Equal(RiskLevel.Moderate, result.Level);
        Assert.Contains(result.TriggeredReasons, r => r.Contains("Declining mood trend"));
    }

    [Fact]
    public void Evaluate_FlatOrImprovingMood_BelowCutoff_ReturnsLow()
    {
        var sut = CreateEngine();
        var responses = new[] { (IsSelfHarm: false, ScoreValue: 1) };

        var result = sut.Evaluate(responses, totalScore: 2, highRiskCutoff: 10, new[] { 2, 3, 4 });

        Assert.Equal(RiskLevel.Low, result.Level);
    }

    [Fact]
    public void Evaluate_HighScoreAndDecliningMood_StaysHighAndListsBothReasons()
    {
        var sut = CreateEngine();
        var responses = new[] { (IsSelfHarm: false, ScoreValue: 2) };

        var result = sut.Evaluate(responses, totalScore: 12, highRiskCutoff: 10, new[] { 4, 3, 2 });

        Assert.Equal(RiskLevel.High, result.Level);
        Assert.Equal(2, result.TriggeredReasons.Count);
    }
}

using Microsoft.EntityFrameworkCore;
using MindCare.Application.DTOs;
using MindCare.Application.Interfaces;
using MindCare.Domain.Entities;
using MindCare.Domain.Enums;

namespace MindCare.Application.Services;

public interface IRiskEngine
{
    RiskEvaluationResult Evaluate(
        IEnumerable<(bool IsSelfHarm, int ScoreValue)> responses,
        int totalScore,
        int highRiskCutoff,
        IReadOnlyList<int> chronologicalLastThreeMoods);

    Task<RiskEvaluationResult> EvaluateAssessmentAsync(Assessment assessment, CancellationToken ct = default);
    Task<RiskEvaluationResult> EvaluateMoodTrendAsync(Guid childId, CancellationToken ct = default);
}

/// <summary>
/// Deterministic, explainable screening risk evaluator.
/// Rules:
/// 1. Any positive self-harm response -> Critical (immediate human counselor review).
/// 2. Total score >= configured cutoff -> High.
/// 3. Strictly declining mood over last 3 check-ins -> Moderate.
/// </summary>
public class RiskEngine(IApplicationDbContext db) : IRiskEngine
{
    public RiskEvaluationResult Evaluate(
        IEnumerable<(bool IsSelfHarm, int ScoreValue)> responses,
        int totalScore,
        int highRiskCutoff,
        IReadOnlyList<int> chronologicalLastThreeMoods)
    {
        var reasons = new List<string>();
        var level = RiskLevel.Low;

        // Rule 1: Self-harm endorsement escalates immediately to Critical
        if (responses.Any(r => r.IsSelfHarm && r.ScoreValue > 0))
        {
            level = RiskLevel.Critical;
            reasons.Add("Self-harm indicator endorsed (Requires immediate human counselor review).");
            return new RiskEvaluationResult(level, reasons);
        }

        // Rule 2: Total screening score >= configured threshold
        if (totalScore >= highRiskCutoff)
        {
            level = RiskLevel.High;
            reasons.Add($"Total score ({totalScore}) met or exceeded configured cutoff ({highRiskCutoff}).");
        }

        // Rule 3: Strictly declining 3-check-in mood trend [oldest -> middle -> newest]
        if (IsStrictlyDecliningTrend(chronologicalLastThreeMoods))
        {
            if (level < RiskLevel.Moderate)
                level = RiskLevel.Moderate;

            reasons.Add($"Declining mood trend over last 3 check-ins ({string.Join(" -> ", chronologicalLastThreeMoods)}).");
        }

        if (reasons.Count == 0)
            reasons.Add("No elevated risk indicators detected.");

        return new RiskEvaluationResult(level, reasons);
    }

    public async Task<RiskEvaluationResult> EvaluateAssessmentAsync(Assessment assessment, CancellationToken ct = default)
    {
        var questionnaire = await db.Questionnaires
            .Include(q => q.Questions)
            .FirstAsync(q => q.Id == assessment.QuestionnaireId, ct);

        var rule = await db.RiskRules
            .FirstOrDefaultAsync(r => r.IsActive && r.QuestionnaireCode == questionnaire.Code, ct);

        int highCutoff = rule?.ThresholdValue ?? 10;

        var questionMap = questionnaire.Questions.ToDictionary(q => q.Id);
        var responsePairs = assessment.Responses
            .Where(r => questionMap.ContainsKey(r.QuestionId))
            .Select(r => (questionMap[r.QuestionId].IsSelfHarmIndicator, r.RawScoreValue))
            .ToList();

        int totalScore = assessment.Scores.FirstOrDefault(s => s.Domain == "Total")?.Score ?? 0;
        var lastThreeMoods = await GetChronologicalLastThreeMoodsAsync(assessment.ChildId, ct);

        return Evaluate(responsePairs, totalScore, highCutoff, lastThreeMoods);
    }

    public async Task<RiskEvaluationResult> EvaluateMoodTrendAsync(Guid childId, CancellationToken ct = default)
    {
        var lastThreeMoods = await GetChronologicalLastThreeMoodsAsync(childId, ct);
        return Evaluate(Array.Empty<(bool, int)>(), totalScore: 0, highRiskCutoff: int.MaxValue, lastThreeMoods);
    }

    private async Task<List<int>> GetChronologicalLastThreeMoodsAsync(Guid childId, CancellationToken ct)
    {
        var lastThreeMoods = await db.MoodCheckins
            .Where(m => m.ChildId == childId)
            .OrderByDescending(m => m.LoggedAt)
            .Take(3)
            .Select(m => m.MoodScore)
            .ToListAsync(ct);

        lastThreeMoods.Reverse();
        return lastThreeMoods;
    }

    private static bool IsStrictlyDecliningTrend(IReadOnlyList<int> moods) =>
        moods.Count == 3 && moods[0] > moods[1] && moods[1] > moods[2];
}

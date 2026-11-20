using Microsoft.EntityFrameworkCore;
using MindCare.Application.Interfaces;
using MindCare.Domain.Entities;
using MindCare.Domain.Enums;

namespace MindCare.Application.Services;

public record RiskEvaluationResult(RiskLevel Level, List<string> TriggeredReasons);

public interface IRiskEngine
{
    RiskEvaluationResult Evaluate(
        IEnumerable<(bool IsSelfHarm, int ScoreValue)> responses,
        int totalScore,
        int highRiskCutoff,
        IReadOnlyList<int> chronologicalLastThreeMoods);

    Task<RiskEvaluationResult> EvaluateAssessmentAsync(Assessment assessment, CancellationToken ct = default);
}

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

        // Rule 1: Any positive self-harm item => CRITICAL (immediate counselor review)
        if (responses.Any(r => r.IsSelfHarm && r.ScoreValue > 0))
        {
            level = RiskLevel.Critical;
            reasons.Add("Self-harm indicator endorsed (Requires immediate human counselor review).");
            return new RiskEvaluationResult(level, reasons);
        }

        // Rule 2: Total score >= configurable cutoff => HIGH
        if (totalScore >= highRiskCutoff)
        {
            level = RiskLevel.High;
            reasons.Add($"Total score ({totalScore}) met or exceeded configured cutoff ({highRiskCutoff}).");
        }

        // Rule 3: Strictly declining trend over last 3 mood check-ins => MODERATE
        // Expects chronological order: [oldest, middle, newest] e.g. [5, 3, 1]
        if (chronologicalLastThreeMoods.Count == 3 &&
            chronologicalLastThreeMoods[0] > chronologicalLastThreeMoods[1] &&
            chronologicalLastThreeMoods[1] > chronologicalLastThreeMoods[2])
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

        int highCutoff = rule?.ThresholdValue ?? 10; // Fallback if no rule configured

        var questionMap = questionnaire.Questions.ToDictionary(q => q.Id);
        var responsePairs = assessment.Responses
            .Where(r => questionMap.ContainsKey(r.QuestionId))
            .Select(r => (questionMap[r.QuestionId].IsSelfHarmIndicator, r.RawScoreValue))
            .ToList();

        int totalScore = assessment.Scores.FirstOrDefault(s => s.Domain == "Total")?.Score ?? 0;

        // Fetch last 3 mood check-ins and reverse to chronological order [oldest -> newest]
        var lastThreeMoods = await db.MoodCheckins
            .Where(m => m.ChildId == assessment.ChildId)
            .OrderByDescending(m => m.LoggedAt)
            .Take(3)
            .Select(m => m.MoodScore)
            .ToListAsync(ct);

        lastThreeMoods.Reverse();

        return Evaluate(responsePairs, totalScore, highCutoff, lastThreeMoods);
    }
}
using MindCare.Domain.Entities;

namespace MindCare.Application.Services;

public interface IScoringService
{
    List<AssessmentScore> CalculateScores(Assessment assessment, IEnumerable<Question> questions);
}

/// <summary>Computes per-domain and total screening scores, handling reverse-scored positive items.</summary>
public class ScoringService : IScoringService
{
    public List<AssessmentScore> CalculateScores(Assessment assessment, IEnumerable<Question> questions)
    {
        var questionMap = questions.ToDictionary(q => q.Id);
        var domainTotals = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        foreach (var response in assessment.Responses)
        {
            if (!questionMap.TryGetValue(response.QuestionId, out var question))
                continue;

            int effectiveScore = response.RawScoreValue;

            if (question.IsReverseScored && question.Options.Count > 0)
            {
                int maxVal = question.Options.Max(o => o.ScoreValue);
                int minVal = question.Options.Min(o => o.ScoreValue);
                effectiveScore = (maxVal + minVal) - response.RawScoreValue;
            }

            domainTotals[question.Domain] = domainTotals.GetValueOrDefault(question.Domain) + effectiveScore;
        }

        var results = domainTotals.Select(kvp => new AssessmentScore
        {
            AssessmentId = assessment.Id,
            Domain = kvp.Key,
            Score = kvp.Value
        }).ToList();

        results.Add(new AssessmentScore
        {
            AssessmentId = assessment.Id,
            Domain = "Total",
            Score = results.Sum(r => r.Score)
        });

        return results;
    }
}

using MindCare.Domain.Entities;

namespace MindCare.Application.Services;

public interface IScoringService
{
    List<AssessmentScore> CalculateScores(Assessment assessment, IEnumerable<Question> questions);
}

public class ScoringService : IScoringService
{
    public List<AssessmentScore> CalculateScores(Assessment assessment, IEnumerable<Question> questions)
    {
        var questionMap = questions.ToDictionary(q => q.Id);
        var domainTotals = new Dictionary<string, int>();

        foreach (var response in assessment.Responses)
        {
            if (!questionMap.TryGetValue(response.QuestionId, out var question))
                continue;

            int effectiveScore = response.RawScoreValue;

            // Handle reverse-scored items (e.g., positive SDQ items)
            if (question.IsReverseScored && question.Options.Count > 0)
            {
                int maxVal = question.Options.Max(o => o.ScoreValue);
                int minVal = question.Options.Min(o => o.ScoreValue);
                effectiveScore = (maxVal + minVal) - response.RawScoreValue;
            }

            if (!domainTotals.ContainsKey(question.Domain))
                domainTotals[question.Domain] = 0;

            domainTotals[question.Domain] += effectiveScore;
        }

        var results = domainTotals.Select(kvp => new AssessmentScore
        {
            AssessmentId = assessment.Id,
            Domain = kvp.Key,
            Score = kvp.Value
        }).ToList();

        // Add Total score across all scored domains
        results.Add(new AssessmentScore
        {
            AssessmentId = assessment.Id,
            Domain = "Total",
            Score = results.Sum(r => r.Score)
        });

        return results;
    }
}
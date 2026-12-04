using Microsoft.EntityFrameworkCore;
using MindCare.Application.DTOs;
using MindCare.Application.Interfaces;
using MindCare.Domain.Enums;

namespace MindCare.Application.Services;

public interface IDashboardService
{
    Task<AnonymizedTrendDto> GetAnonymizedClassTrendAsync(Guid classId, CancellationToken ct = default);
    Task<AnonymizedTrendDto> GetAnonymizedSchoolTrendAsync(Guid schoolId, CancellationToken ct = default);
    Task<List<ChildProgressPointDto>> GetChildProgressAsync(Guid childId, CancellationToken ct = default);
    Task<List<MultiInformantDomainRowDto>> GetMultiInformantComparisonAsync(Guid childId, CancellationToken ct = default);
}

/// <summary>
/// Produces individual progress trajectories, multi-informant comparisons, and aggregate trends
/// with strict k-anonymity suppression (groups < 5 students are suppressed).
/// </summary>
public class DashboardService(IApplicationDbContext db) : IDashboardService
{
    private const int MinGroupSize = 5;

    public async Task<AnonymizedTrendDto> GetAnonymizedClassTrendAsync(Guid classId, CancellationToken ct = default)
    {
        var classroom = await db.Classes.FindAsync(new object[] { classId }, ct);
        string groupName = classroom?.Name ?? "Unknown Class";

        var scores = await db.AssessmentScores
            .Include(s => s.Assessment).ThenInclude(a => a.Child)
            .Where(s => s.Assessment.Child.ClassId == classId && s.Domain == "Total")
            .ToListAsync(ct);

        return BuildTrend(groupName, scores.Select(s => (s.Assessment.ChildId, s.Score)).ToList());
    }

    public async Task<AnonymizedTrendDto> GetAnonymizedSchoolTrendAsync(Guid schoolId, CancellationToken ct = default)
    {
        var school = await db.Schools.FindAsync(new object[] { schoolId }, ct);
        string groupName = school?.Name ?? "Unknown School";

        var scores = await db.AssessmentScores
            .Include(s => s.Assessment).ThenInclude(a => a.Child)
            .Where(s => s.Assessment.Child.SchoolId == schoolId && s.Domain == "Total")
            .ToListAsync(ct);

        return BuildTrend(groupName, scores.Select(s => (s.Assessment.ChildId, s.Score)).ToList());
    }

    public async Task<List<ChildProgressPointDto>> GetChildProgressAsync(Guid childId, CancellationToken ct = default) =>
        await db.Assessments
            .Include(a => a.Questionnaire)
            .Include(a => a.Scores)
            .Where(a => a.ChildId == childId)
            .OrderBy(a => a.CompletedOn)
            .Select(a => new ChildProgressPointDto(
                a.CompletedOn,
                a.Questionnaire.Code,
                a.RespondentType.ToString(),
                a.Scores.Where(s => s.Domain == "Total").Select(s => s.Score).FirstOrDefault()))
            .ToListAsync(ct);

    public async Task<List<MultiInformantDomainRowDto>> GetMultiInformantComparisonAsync(Guid childId, CancellationToken ct = default)
    {
        var assessments = await db.Assessments
            .Include(a => a.Scores)
            .Where(a => a.ChildId == childId)
            .OrderByDescending(a => a.CompletedOn)
            .ToListAsync(ct);

        var latestByRespondent = assessments
            .GroupBy(a => a.RespondentType)
            .ToDictionary(g => g.Key, g => g.First());

        var allDomains = latestByRespondent.Values
            .SelectMany(a => a.Scores.Select(s => s.Domain))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(d => d == "Total" ? 1 : 0)
            .ThenBy(d => d)
            .ToList();

        int? GetScore(RespondentType respondent, string domain)
        {
            if (!latestByRespondent.TryGetValue(respondent, out var assessment))
                return null;
            return assessment.Scores.FirstOrDefault(s => s.Domain.Equals(domain, StringComparison.OrdinalIgnoreCase))?.Score;
        }

        return allDomains
            .Select(domain => new MultiInformantDomainRowDto(
                domain,
                GetScore(RespondentType.Child, domain),
                GetScore(RespondentType.Parent, domain),
                GetScore(RespondentType.Teacher, domain)))
            .ToList();
    }

    private static AnonymizedTrendDto BuildTrend(string groupName, List<(Guid ChildId, int Score)> scores)
    {
        int distinctStudents = scores.Select(s => s.ChildId).Distinct().Count();
        if (distinctStudents < MinGroupSize)
        {
            return new AnonymizedTrendDto(
                groupName,
                distinctStudents,
                IsSuppressed: true,
                AverageTotalScore: null,
                SuppressionMessage: $"Suppressed for privacy (fewer than {MinGroupSize} students).");
        }

        return new AnonymizedTrendDto(
            groupName,
            distinctStudents,
            IsSuppressed: false,
            AverageTotalScore: Math.Round(scores.Average(s => s.Score), 2),
            SuppressionMessage: null);
    }
}

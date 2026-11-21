using Microsoft.EntityFrameworkCore;
using MindCare.Application.Interfaces;

namespace MindCare.Application.Services;

public record AnonymizedTrendDto(
    string GroupName,
    int StudentCount,
    bool IsSuppressed,
    double? AverageTotalScore,
    string? SuppressionMessage);

public record ChildProgressPointDto(DateTime Date, string QuestionnaireCode, string Respondent, int TotalScore);

public interface IDashboardService
{
    Task<AnonymizedTrendDto> GetAnonymizedClassTrendAsync(Guid classId, CancellationToken ct = default);
    Task<AnonymizedTrendDto> GetAnonymizedSchoolTrendAsync(Guid schoolId, CancellationToken ct = default);
    Task<List<ChildProgressPointDto>> GetChildProgressAsync(Guid childId, CancellationToken ct = default);
}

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

        int distinctStudents = scores.Select(s => s.Assessment.ChildId).Distinct().Count();

        if (distinctStudents < MinGroupSize)
        {
            return new AnonymizedTrendDto(
                groupName, distinctStudents, IsSuppressed: true, AverageTotalScore: null,
                SuppressionMessage: $"Suppressed for privacy (fewer than {MinGroupSize} students).");
        }

        return new AnonymizedTrendDto(groupName, distinctStudents, IsSuppressed: false, Math.Round(scores.Average(s => s.Score), 2), null);
    }

    public async Task<AnonymizedTrendDto> GetAnonymizedSchoolTrendAsync(Guid schoolId, CancellationToken ct = default)
    {
        var school = await db.Schools.FindAsync(new object[] { schoolId }, ct);
        string groupName = school?.Name ?? "Unknown School";

        var scores = await db.AssessmentScores
            .Include(s => s.Assessment).ThenInclude(a => a.Child)
            .Where(s => s.Assessment.Child.SchoolId == schoolId && s.Domain == "Total")
            .ToListAsync(ct);

        int distinctStudents = scores.Select(s => s.Assessment.ChildId).Distinct().Count();

        if (distinctStudents < MinGroupSize)
        {
            return new AnonymizedTrendDto(
                groupName, distinctStudents, IsSuppressed: true, AverageTotalScore: null,
                SuppressionMessage: $"Suppressed for privacy (fewer than {MinGroupSize} students).");
        }

        return new AnonymizedTrendDto(groupName, distinctStudents, IsSuppressed: false, Math.Round(scores.Average(s => s.Score), 2), null);
    }

    public async Task<List<ChildProgressPointDto>> GetChildProgressAsync(Guid childId, CancellationToken ct = default)
    {
        return await db.Assessments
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
    }
}
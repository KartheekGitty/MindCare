using Microsoft.EntityFrameworkCore;
using MindCare.Application.Interfaces;
using MindCare.Domain.Entities;
using MindCare.Domain.Enums;

namespace MindCare.Application.Services;

public interface IMoodCheckinService
{
    Task<MoodCheckin> LogMoodAsync(Guid childId, string studentUserId, int moodScore, string? optionalNote = null, CancellationToken ct = default);
    Task<List<MoodCheckin>> GetRecentMoodsAsync(Guid childId, int count = 7, CancellationToken ct = default);
}

public class MoodCheckinService(
    IApplicationDbContext db,
    IConsentService consentService,
    IRiskEngine riskEngine,
    IAlertAndInterventionService alertService) : IMoodCheckinService
{
    public async Task<MoodCheckin> LogMoodAsync(Guid childId, string studentUserId, int moodScore, string? optionalNote = null, CancellationToken ct = default)
    {
        if (moodScore < 1 || moodScore > 5)
            throw new ArgumentOutOfRangeException(nameof(moodScore), "Mood score must be between 1 and 5.");

        if (string.IsNullOrWhiteSpace(studentUserId)
            || !await db.Children.AnyAsync(child => child.Id == childId && child.UserId == studentUserId, ct))
        {
            throw new UnauthorizedAccessException("This student account is not linked to the selected student.");
        }

        if (!await consentService.HasActiveConsentAndAssentAsync(childId, ct))
            throw new InvalidOperationException("Mood check-in blocked: Active guardian consent and child assent are required.");

        var checkin = new MoodCheckin
        {
            ChildId = childId,
            MoodScore = moodScore,
            OptionalNote = string.IsNullOrWhiteSpace(optionalNote) ? null : optionalNote.Trim(),
            LoggedAt = DateTime.UtcNow
        };

        db.MoodCheckins.Add(checkin);
        await db.SaveChangesAsync(ct);

        // Check for a 3-check-in declining mood trend and alert counselors if not already flagged today
        var risk = await riskEngine.EvaluateMoodTrendAsync(childId, ct);
        if (risk.Level >= RiskLevel.Moderate)
        {
            var todayUtc = DateTime.UtcNow.Date;
            bool alreadyFlaggedToday = await db.Alerts.AnyAsync(a =>
                a.ChildId == childId
                && a.AssessmentId == null
                && a.Status != AlertStatus.Resolved
                && a.CreatedAt >= todayUtc, ct);

            if (!alreadyFlaggedToday)
                await alertService.TriggerAlertIfNeededAsync(childId, null, risk, ct);
        }

        return checkin;
    }

    public async Task<List<MoodCheckin>> GetRecentMoodsAsync(Guid childId, int count = 7, CancellationToken ct = default) =>
        await db.MoodCheckins
            .Where(m => m.ChildId == childId)
            .OrderByDescending(m => m.LoggedAt)
            .Take(count)
            .ToListAsync(ct);
}

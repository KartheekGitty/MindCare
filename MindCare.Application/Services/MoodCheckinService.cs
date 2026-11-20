using Microsoft.EntityFrameworkCore;
using MindCare.Application.Interfaces;
using MindCare.Domain.Entities;

namespace MindCare.Application.Services;

public interface IMoodCheckinService
{
    Task<MoodCheckin> LogMoodAsync(Guid childId, int moodScore, string? optionalNote = null, CancellationToken ct = default);
    Task<List<MoodCheckin>> GetRecentMoodsAsync(Guid childId, int count = 7, CancellationToken ct = default);
}

public class MoodCheckinService(IApplicationDbContext db, IConsentService consentService) : IMoodCheckinService
{
    public async Task<MoodCheckin> LogMoodAsync(Guid childId, int moodScore, string? optionalNote = null, CancellationToken ct = default)
    {
        if (moodScore < 1 || moodScore > 5)
            throw new ArgumentOutOfRangeException(nameof(moodScore), "Mood score must be between 1 and 5.");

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
        return checkin;
    }

    public async Task<List<MoodCheckin>> GetRecentMoodsAsync(Guid childId, int count = 7, CancellationToken ct = default)
    {
        return await db.MoodCheckins
            .Where(m => m.ChildId == childId)
            .OrderByDescending(m => m.LoggedAt)
            .Take(count)
            .ToListAsync(ct);
    }
}
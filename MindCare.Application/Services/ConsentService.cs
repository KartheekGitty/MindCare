using Microsoft.EntityFrameworkCore;
using MindCare.Application.Interfaces;
using MindCare.Domain.Entities;
using MindCare.Domain.Enums;

namespace MindCare.Application.Services;

public interface IConsentService
{
    Task<bool> HasActiveGuardianConsentAsync(Guid childId, CancellationToken ct = default);
    Task<bool> HasActiveConsentAndAssentAsync(Guid childId, CancellationToken ct = default);
    Task<Consent> GrantGuardianConsentAsync(string guardianUserId, Guid childId, CancellationToken ct = default);
    Task<Consent> GrantChildAssentAsync(string childUserId, Guid childId, CancellationToken ct = default);
    Task RevokeGuardianConsentAsync(string guardianUserId, Guid childId, CancellationToken ct = default);
    Task RevokeChildAssentAsync(string childUserId, Guid childId, CancellationToken ct = default);
    Task<List<Consent>> GetChildConsentsAsync(Guid childId, CancellationToken ct = default);
}

/// <summary>
/// Enforces DPDP Act (2023) Section 9 verifiable parental consent plus independent student assent.
/// Assessments and mood check-ins are blocked unless both are active.
/// </summary>
public class ConsentService(IApplicationDbContext db) : IConsentService
{
    public Task<bool> HasActiveGuardianConsentAsync(Guid childId, CancellationToken ct = default) =>
        db.Consents.AnyAsync(c =>
            c.ChildId == childId
            && c.Type == ConsentType.GuardianConsent
            && c.RevokedOn == null
            && c.GuardianId != null
            && db.ChildGuardians.Any(link =>
                link.ChildId == childId
                && link.GuardianId == c.GuardianId
                && link.Guardian.UserId != null), ct);

    public async Task<bool> HasActiveConsentAndAssentAsync(Guid childId, CancellationToken ct = default)
    {
        if (!await HasActiveGuardianConsentAsync(childId, ct))
            return false;

        return await db.Consents.AnyAsync(c =>
            c.ChildId == childId
            && c.Type == ConsentType.ChildAssent
            && c.RevokedOn == null
            && c.Child.UserId != null, ct);
    }

    public async Task<Consent> GrantGuardianConsentAsync(string guardianUserId, Guid childId, CancellationToken ct = default)
    {
        var guardian = await db.Guardians.SingleOrDefaultAsync(g => g.UserId == guardianUserId, ct)
            ?? throw new UnauthorizedAccessException("No guardian account is linked to this user.");

        var isLinked = await db.ChildGuardians.AnyAsync(
            link => link.ChildId == childId && link.GuardianId == guardian.Id, ct);
        if (!isLinked)
            throw new UnauthorizedAccessException("This guardian account is not linked to the selected student.");

        var existingConsent = await db.Consents.FirstOrDefaultAsync(c =>
            c.ChildId == childId
            && c.GuardianId == guardian.Id
            && c.Type == ConsentType.GuardianConsent
            && c.RevokedOn == null, ct);
        if (existingConsent is not null)
            return existingConsent;

        var consent = new Consent
        {
            ChildId = childId,
            GuardianId = guardian.Id,
            Type = ConsentType.GuardianConsent,
            GrantedOn = DateTime.UtcNow
        };

        db.Consents.Add(consent);
        await db.SaveChangesAsync(ct);
        return consent;
    }

    public async Task<Consent> GrantChildAssentAsync(string childUserId, Guid childId, CancellationToken ct = default)
    {
        var child = await db.Children.SingleOrDefaultAsync(
            c => c.Id == childId && c.UserId == childUserId, ct)
            ?? throw new UnauthorizedAccessException("This student account is not linked to the selected student.");

        if (!await HasActiveGuardianConsentAsync(child.Id, ct))
            throw new InvalidOperationException("A linked guardian must provide active consent before the student can assent.");

        var existingConsent = await db.Consents.FirstOrDefaultAsync(c =>
            c.ChildId == child.Id
            && c.Type == ConsentType.ChildAssent
            && c.RevokedOn == null, ct);
        if (existingConsent is not null)
            return existingConsent;

        var consent = new Consent
        {
            ChildId = child.Id,
            Type = ConsentType.ChildAssent,
            GrantedOn = DateTime.UtcNow
        };

        db.Consents.Add(consent);
        await db.SaveChangesAsync(ct);
        return consent;
    }

    public async Task RevokeGuardianConsentAsync(string guardianUserId, Guid childId, CancellationToken ct = default)
    {
        var guardian = await db.Guardians.SingleOrDefaultAsync(g => g.UserId == guardianUserId, ct)
            ?? throw new UnauthorizedAccessException("No guardian account is linked to this user.");

        var consents = await db.Consents
            .Where(c => c.ChildId == childId
                && c.GuardianId == guardian.Id
                && c.Type == ConsentType.GuardianConsent
                && c.RevokedOn == null)
            .ToListAsync(ct);

        if (consents.Count == 0)
            return;

        foreach (var consent in consents)
            consent.RevokedOn = DateTime.UtcNow;

        // If no other linked guardian still has active consent, cascade-revoke student assent too
        var anotherGuardianConsentIsActive = await db.Consents.AnyAsync(c =>
            c.ChildId == childId
            && c.Type == ConsentType.GuardianConsent
            && c.GuardianId != guardian.Id
            && c.RevokedOn == null
            && db.ChildGuardians.Any(link =>
                link.ChildId == childId
                && link.GuardianId == c.GuardianId
                && link.Guardian.UserId != null), ct);

        if (!anotherGuardianConsentIsActive)
        {
            var studentAssents = await db.Consents
                .Where(c => c.ChildId == childId
                    && c.Type == ConsentType.ChildAssent
                    && c.RevokedOn == null)
                .ToListAsync(ct);

            foreach (var assent in studentAssents)
                assent.RevokedOn = DateTime.UtcNow;
        }

        await db.SaveChangesAsync(ct);
    }

    public async Task RevokeChildAssentAsync(string childUserId, Guid childId, CancellationToken ct = default)
    {
        var child = await db.Children.SingleOrDefaultAsync(
            c => c.Id == childId && c.UserId == childUserId, ct)
            ?? throw new UnauthorizedAccessException("This student account is not linked to the selected student.");

        var consents = await db.Consents
            .Where(c => c.ChildId == child.Id
                && c.Type == ConsentType.ChildAssent
                && c.RevokedOn == null)
            .ToListAsync(ct);

        if (consents.Count == 0)
            return;

        foreach (var consent in consents)
            consent.RevokedOn = DateTime.UtcNow;

        await db.SaveChangesAsync(ct);
    }

    public async Task<List<Consent>> GetChildConsentsAsync(Guid childId, CancellationToken ct = default) =>
        await db.Consents
            .Where(c => c.ChildId == childId)
            .OrderByDescending(c => c.GrantedOn)
            .ToListAsync(ct);
}

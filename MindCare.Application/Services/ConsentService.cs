using Microsoft.EntityFrameworkCore;
using MindCare.Application.Interfaces;
using MindCare.Domain.Entities;
using MindCare.Domain.Enums;

namespace MindCare.Application.Services;

public interface IConsentService
{
    Task<bool> HasActiveConsentAndAssentAsync(Guid childId, CancellationToken ct = default);
    Task<Consent> GrantConsentAsync(Guid childId, Guid? guardianId, ConsentType type, CancellationToken ct = default);
    Task RevokeConsentAsync(Guid consentId, CancellationToken ct = default);
    Task<List<Consent>> GetChildConsentsAsync(Guid childId, CancellationToken ct = default);
}

public class ConsentService(IApplicationDbContext db) : IConsentService
{
    public async Task<bool> HasActiveConsentAndAssentAsync(Guid childId, CancellationToken ct = default)
    {
        var activeTypes = await db.Consents
            .Where(c => c.ChildId == childId && c.RevokedOn == null)
            .Select(c => c.Type)
            .Distinct()
            .ToListAsync(ct);

        return activeTypes.Contains(ConsentType.GuardianConsent)
            && activeTypes.Contains(ConsentType.ChildAssent);
    }

    public async Task<Consent> GrantConsentAsync(Guid childId, Guid? guardianId, ConsentType type, CancellationToken ct = default)
    {
        if (type == ConsentType.GuardianConsent && guardianId == null)
            throw new ArgumentException("GuardianId is required for GuardianConsent.");

        var consent = new Consent
        {
            ChildId = childId,
            GuardianId = guardianId,
            Type = type,
            GrantedOn = DateTime.UtcNow
        };

        db.Consents.Add(consent);
        await db.SaveChangesAsync(ct);
        return consent;
    }

    public async Task RevokeConsentAsync(Guid consentId, CancellationToken ct = default)
    {
        var consent = await db.Consents.FindAsync(new object[] { consentId }, ct)
            ?? throw new KeyNotFoundException("Consent record not found.");

        consent.RevokedOn = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
    }

    public async Task<List<Consent>> GetChildConsentsAsync(Guid childId, CancellationToken ct = default)
    {
        return await db.Consents
            .Where(c => c.ChildId == childId)
            .OrderByDescending(c => c.GrantedOn)
            .ToListAsync(ct);
    }
}
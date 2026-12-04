using Microsoft.EntityFrameworkCore;
using MindCare.Application.DTOs;
using MindCare.Application.Interfaces;
using MindCare.Domain.Entities;
using MindCare.Domain.Enums;

namespace MindCare.Application.Services;

public interface IAlertAndInterventionService
{
    Task<Alert?> TriggerAlertIfNeededAsync(Guid childId, Guid? assessmentId, RiskEvaluationResult risk, CancellationToken ct = default);
    Task<List<Alert>> GetCounselorQueueAsync(AlertStatus? statusFilter = null, CancellationToken ct = default);
    Task UpdateAlertStatusAsync(Guid alertId, AlertStatus newStatus, string counselorUserId, CancellationToken ct = default);
    Task<Intervention> AddInterventionAsync(Guid alertId, Guid childId, InterventionType type, string notes, DateTime? followUpDate, string userId, CancellationToken ct = default);
    Task UpdateInterventionStatusAsync(Guid interventionId, string status, CancellationToken ct = default);
    Task<CaseNote> AddCaseNoteAsync(Guid childId, string authorUserId, string content, bool isConfidential, CancellationToken ct = default);
    Task<List<CaseNote>> GetVisibleCaseNotesAsync(Guid childId, string requestingUserId, bool isAdmin, CancellationToken ct = default);
}

public class AlertAndInterventionService(
    IApplicationDbContext db,
    IAlertNotifier alertNotifier,
    IEmailSender emailSender,
    ISmsSender smsSender) : IAlertAndInterventionService
{
    public async Task<Alert?> TriggerAlertIfNeededAsync(Guid childId, Guid? assessmentId, RiskEvaluationResult risk, CancellationToken ct = default)
    {
        if (risk.Level == RiskLevel.Low)
            return null;

        bool isUrgent = risk.Level == RiskLevel.Critical;
        var alert = new Alert
        {
            ChildId = childId,
            AssessmentId = assessmentId,
            RiskLevel = risk.Level,
            IsUrgentSelfHarm = isUrgent,
            ReasonSummary = string.Join(" | ", risk.TriggeredReasons),
            Status = AlertStatus.New,
            CreatedAt = DateTime.UtcNow
        };

        db.Alerts.Add(alert);
        await db.SaveChangesAsync(ct);

        // 1. Real-time push to connected counselors
        await alertNotifier.BroadcastToCounselorsAsync(alert, ct);

        // 2. Counselor email notification
        string priorityPrefix = isUrgent ? "[URGENT - SELF-HARM FLAG]" : $"[{risk.Level} RISK]";
        await emailSender.SendEmailAsync(
            "counselor@mindcare.local",
            $"{priorityPrefix} MindCare Alert for Child {childId}",
            $"Reasons: {alert.ReasonSummary}",
            ct);

        // 3. Urgent SMS escalation for Critical / Self-Harm flags
        if (isUrgent)
        {
            await smsSender.SendSmsAsync(
                "+910000000000",
                $"URGENT MindCare Alert: Immediate counselor review required for case {alert.Id}.",
                ct);
        }

        // 4. Privacy-safe guardian notification for High / Critical alerts (never discloses raw answers or notes)
        if (risk.Level >= RiskLevel.High)
        {
            var guardianEmails = await db.ChildGuardians
                .Where(cg => cg.ChildId == childId && !string.IsNullOrEmpty(cg.Guardian.Email))
                .Select(cg => cg.Guardian.Email)
                .Distinct()
                .ToListAsync(ct);

            foreach (var guardianEmail in guardianEmails)
            {
                await emailSender.SendEmailAsync(
                    guardianEmail,
                    "MindCare Support Notice: Counselor Follow-Up Scheduled",
                    "A recent well-being check-in indicates your child may benefit from supportive counselor follow-up. Please sign in to MindCare or contact your school counselor.",
                    ct);
            }
        }

        return alert;
    }

    public async Task<List<Alert>> GetCounselorQueueAsync(AlertStatus? statusFilter = null, CancellationToken ct = default)
    {
        var query = db.Alerts
            .Include(a => a.Child)
            .ThenInclude(c => c.Classroom)
            .Include(a => a.Interventions)
            .OrderByDescending(a => a.IsUrgentSelfHarm)
            .ThenByDescending(a => a.RiskLevel)
            .ThenBy(a => a.CreatedAt)
            .AsQueryable();

        if (statusFilter.HasValue)
            query = query.Where(a => a.Status == statusFilter.Value);

        return await query.ToListAsync(ct);
    }

    public async Task UpdateAlertStatusAsync(Guid alertId, AlertStatus newStatus, string counselorUserId, CancellationToken ct = default)
    {
        var alert = await db.Alerts.FindAsync(new object[] { alertId }, ct)
            ?? throw new KeyNotFoundException("Alert not found.");

        alert.Status = newStatus;
        alert.AssignedCounselorUserId ??= counselorUserId;
        if (newStatus == AlertStatus.Resolved)
            alert.ResolvedAt = DateTime.UtcNow;

        await db.SaveChangesAsync(ct);
    }

    public async Task<Intervention> AddInterventionAsync(
        Guid alertId,
        Guid childId,
        InterventionType type,
        string notes,
        DateTime? followUpDate,
        string userId,
        CancellationToken ct = default)
    {
        var intervention = new Intervention
        {
            AlertId = alertId,
            ChildId = childId,
            Type = type,
            Notes = notes.Trim(),
            FollowUpDate = followUpDate,
            CreatedByUserId = userId,
            CreatedAt = DateTime.UtcNow
        };

        db.Interventions.Add(intervention);
        await db.SaveChangesAsync(ct);
        return intervention;
    }

    public async Task UpdateInterventionStatusAsync(Guid interventionId, string status, CancellationToken ct = default)
    {
        if (status is not ("Scheduled" or "Completed" or "Cancelled"))
            throw new ArgumentException("Status must be Scheduled, Completed, or Cancelled.", nameof(status));

        var intervention = await db.Interventions.FindAsync(new object[] { interventionId }, ct)
            ?? throw new KeyNotFoundException("Intervention not found.");

        intervention.Status = status;
        await db.SaveChangesAsync(ct);
    }

    public async Task<CaseNote> AddCaseNoteAsync(Guid childId, string authorUserId, string content, bool isConfidential, CancellationToken ct = default)
    {
        var note = new CaseNote
        {
            ChildId = childId,
            AuthorUserId = authorUserId,
            Content = content.Trim(),
            IsConfidential = isConfidential,
            CreatedAt = DateTime.UtcNow
        };

        db.CaseNotes.Add(note);
        await db.SaveChangesAsync(ct);
        return note;
    }

    public async Task<List<CaseNote>> GetVisibleCaseNotesAsync(Guid childId, string requestingUserId, bool isAdmin, CancellationToken ct = default)
    {
        var notes = await db.CaseNotes
            .Where(n => n.ChildId == childId && (!n.IsConfidential || n.AuthorUserId == requestingUserId || isAdmin))
            .OrderByDescending(n => n.CreatedAt)
            .ToListAsync(ct);

        db.AuditLogs.Add(new AuditLog
        {
            UserId = string.IsNullOrWhiteSpace(requestingUserId) ? "System" : requestingUserId,
            EntityName = nameof(CaseNote),
            EntityId = childId.ToString(),
            Action = "Viewed",
            Timestamp = DateTime.UtcNow,
            Details = $"Viewed {notes.Count} case note(s)."
        });
        await db.SaveChangesAsync(ct);

        return notes;
    }
}

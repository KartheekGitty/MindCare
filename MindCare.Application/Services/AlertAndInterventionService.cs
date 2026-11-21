using Microsoft.EntityFrameworkCore;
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
        if (risk.Level == RiskLevel.Low) return null;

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

        // 1. Real-time SignalR push to all connected counselors
        await alertNotifier.BroadcastToCounselorsAsync(alert, ct);

        // 2. Email notification
        string priorityPrefix = isUrgent ? "[URGENT - SELF-HARM FLAG]" : $"[{risk.Level} RISK]";
        await emailSender.SendEmailAsync(
            "counselor@mindcare.local",
            $"{priorityPrefix} MindCare Alert for Child {childId}",
            $"Reasons: {alert.ReasonSummary}",
            ct);

        // 3. High-priority SMS path for Critical / Self-Harm alerts
        if (isUrgent)
        {
            await smsSender.SendSmsAsync("+910000000000", $"URGENT MindCare Alert: Immediate counselor review required for case {alert.Id}.", ct);
        }

        return alert;
    }

    public async Task<List<Alert>> GetCounselorQueueAsync(AlertStatus? statusFilter = null, CancellationToken ct = default)
    {
        var query = db.Alerts
            .Include(a => a.Child)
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

    public async Task<Intervention> AddInterventionAsync(Guid alertId, Guid childId, InterventionType type, string notes, DateTime? followUpDate, string userId, CancellationToken ct = default)
    {
        var intervention = new Intervention
        {
            AlertId = alertId,
            ChildId = childId,
            Type = type,
            Notes = notes,
            FollowUpDate = followUpDate,
            CreatedByUserId = userId
        };

        db.Interventions.Add(intervention);
        await db.SaveChangesAsync(ct);
        return intervention;
    }

    public async Task<CaseNote> AddCaseNoteAsync(Guid childId, string authorUserId, string content, bool isConfidential, CancellationToken ct = default)
    {
        var note = new CaseNote
        {
            ChildId = childId,
            AuthorUserId = authorUserId,
            Content = content,
            IsConfidential = isConfidential
        };

        db.CaseNotes.Add(note);
        await db.SaveChangesAsync(ct);
        return note;
    }

    public async Task<List<CaseNote>> GetVisibleCaseNotesAsync(Guid childId, string requestingUserId, bool isAdmin, CancellationToken ct = default)
    {
        return await db.CaseNotes
            .Where(n => n.ChildId == childId && (!n.IsConfidential || n.AuthorUserId == requestingUserId || isAdmin))
            .OrderByDescending(n => n.CreatedAt)
            .ToListAsync(ct);
    }
}
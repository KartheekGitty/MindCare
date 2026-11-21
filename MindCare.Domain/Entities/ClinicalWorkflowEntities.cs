using MindCare.Domain.Enums;

namespace MindCare.Domain.Entities;

public class Alert
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ChildId { get; set; }
    public Child Child { get; set; } = null!;

    public Guid? AssessmentId { get; set; }
    public RiskLevel RiskLevel { get; set; }
    public bool IsUrgentSelfHarm { get; set; }
    public string ReasonSummary { get; set; } = string.Empty;

    public AlertStatus Status { get; set; } = AlertStatus.New;
    public string? AssignedCounselorUserId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ResolvedAt { get; set; }

    public ICollection<Intervention> Interventions { get; set; } = new List<Intervention>();
}

public class Intervention
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AlertId { get; set; }
    public Alert Alert { get; set; } = null!;

    public Guid ChildId { get; set; }
    public Child Child { get; set; } = null!;

    public InterventionType Type { get; set; }
    public string Notes { get; set; } = string.Empty;
    public string Status { get; set; } = "Scheduled"; // Scheduled, Completed, Cancelled
    public DateTime? FollowUpDate { get; set; }
    public string CreatedByUserId { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class CaseNote
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ChildId { get; set; }
    public Child Child { get; set; } = null!;

    public string AuthorUserId { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty; // Encrypted in Phase 7
    public bool IsConfidential { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
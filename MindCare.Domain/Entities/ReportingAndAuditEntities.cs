namespace MindCare.Domain.Entities;

public class AuditLog
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string UserId { get; set; } = "System";
    public string EntityName { get; set; } = string.Empty;
    public string EntityId { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty; // Added, Modified, Deleted, Viewed
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
    public string? Details { get; set; }
}

public class ResourceItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Title { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty; // Helpline, CopingTip, Referral
    public string TargetAudience { get; set; } = "All"; // Child, Parent, Teacher, All
    public string Description { get; set; } = string.Empty;
    public string? ContactNumber { get; set; }
    public string? Url { get; set; }
    public bool IsCrisisHelpline { get; set; }
}
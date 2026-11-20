using MindCare.Domain.Enums;

namespace MindCare.Domain.Entities;

public class MoodCheckin
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ChildId { get; set; }
    public Child Child { get; set; } = null!;

    // 1 = Very Sad (😢), 2 = Sad (😟), 3 = Okay (😐), 4 = Good (🙂), 5 = Great (😄)
    public int MoodScore { get; set; }
    public string? OptionalNote { get; set; } // Will be column-encrypted in Phase 7
    public DateTime LoggedAt { get; set; } = DateTime.UtcNow;
}

public class RiskRule
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string QuestionnaireCode { get; set; } = string.Empty; // e.g., "PHQ-A", "SDQ-Child", "GLOBAL"
    public string RuleName { get; set; } = string.Empty;
    public int ThresholdValue { get; set; }
    public RiskLevel ResultingRiskLevel { get; set; }
    public bool IsActive { get; set; } = true;
    public string ClinicalValidationNote { get; set; } = "TO BE VALIDATED BY A CLINICIAN";
}
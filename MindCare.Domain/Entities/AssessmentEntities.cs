using MindCare.Domain.Enums;

namespace MindCare.Domain.Entities;

public class Questionnaire
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Code { get; set; } = string.Empty; // e.g., "SDQ-Child", "PHQ-A", "PSC-17", "SCARED"
    public string Title { get; set; } = string.Empty;
    public RespondentType TargetRespondent { get; set; }
    public int Version { get; set; } = 1;
    public bool IsActive { get; set; } = true;
    public string LicensingNote { get; set; } = "Placeholder/paraphrased items. VERIFY LICENSING before clinical use.";

    public ICollection<Question> Questions { get; set; } = new List<Question>();
}

public class Question
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid QuestionnaireId { get; set; }
    public Questionnaire Questionnaire { get; set; } = null!;

    public int OrderIndex { get; set; }
    public string Text { get; set; } = string.Empty;
    public string Domain { get; set; } = string.Empty; // e.g., "Emotional", "Conduct", "SelfHarm"
    public bool IsSelfHarmIndicator { get; set; }
    public bool IsReverseScored { get; set; }

    public ICollection<QuestionOption> Options { get; set; } = new List<QuestionOption>();
}

public class QuestionOption
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid QuestionId { get; set; }
    public Question Question { get; set; } = null!;

    public string Label { get; set; } = string.Empty; // e.g., "Not True", "Somewhat True", "Certainly True"
    public int ScoreValue { get; set; }
}

public class Assessment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ChildId { get; set; }
    public Child Child { get; set; } = null!;

    public Guid QuestionnaireId { get; set; }
    public Questionnaire Questionnaire { get; set; } = null!;

    public RespondentType RespondentType { get; set; }
    public string SubmittedByUserId { get; set; } = string.Empty;
    public DateTime CompletedOn { get; set; } = DateTime.UtcNow;

    public ICollection<Response> Responses { get; set; } = new List<Response>();
    public ICollection<AssessmentScore> Scores { get; set; } = new List<AssessmentScore>();
}

public class Response
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AssessmentId { get; set; }
    public Assessment Assessment { get; set; } = null!;

    public Guid QuestionId { get; set; }
    public Question Question { get; set; } = null!;

    public Guid SelectedOptionId { get; set; }
    public int RawScoreValue { get; set; }
}

public class AssessmentScore
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AssessmentId { get; set; }
    public Assessment Assessment { get; set; } = null!;

    public string Domain { get; set; } = string.Empty; // Domain name or "Total"
    public int Score { get; set; }
    public RiskLevel RiskLevel { get; set; } = RiskLevel.Low;
}
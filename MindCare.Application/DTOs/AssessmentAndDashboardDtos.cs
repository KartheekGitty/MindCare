using MindCare.Domain.Entities;
using MindCare.Domain.Enums;

namespace MindCare.Application.DTOs;

public record SubmitResponseDto(Guid QuestionId, Guid SelectedOptionId);

public record RiskEvaluationResult(RiskLevel Level, List<string> TriggeredReasons);

public record AssessmentSubmissionResult(
    Assessment Assessment,
    RiskEvaluationResult RiskEvaluation,
    Alert? TriggeredAlert);

public record AnonymizedTrendDto(
    string GroupName,
    int StudentCount,
    bool IsSuppressed,
    double? AverageTotalScore,
    string? SuppressionMessage);

public record ChildProgressPointDto(
    DateTime Date,
    string QuestionnaireCode,
    string Respondent,
    int TotalScore);

/// <summary>Side-by-side comparison of latest screening scores from Child, Parent, and Teacher informants.</summary>
public record MultiInformantDomainRowDto(
    string Domain,
    int? ChildScore,
    int? ParentScore,
    int? TeacherScore);

namespace MindCare.Domain.Enums;

public enum UserRole
{
    Admin,
    Counselor,
    Teacher,
    Guardian,
    Child
}

public enum ConsentType
{
    GuardianConsent,
    ChildAssent
}

public enum RespondentType
{
    Child,
    Parent,
    Teacher
}

public enum RiskLevel
{
    Low = 0,
    Moderate = 1,
    High = 2,
    Critical = 3
}

public enum AlertStatus
{
    New,
    Acknowledged,
    InProgress,
    Resolved
}

public enum InterventionType
{
    CounselingSession,
    ParentMeeting,
    ExternalReferral
}
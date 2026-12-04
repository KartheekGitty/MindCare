namespace MindCare.Domain.Enums;

/// <summary>Application roles enforcing least-privilege access across school, home, and clinical workflows.</summary>
public enum UserRole
{
    Admin,
    Counselor,
    Teacher,
    Guardian,
    Child
}

/// <summary>DPDP Act Section 9 two-party permission model: guardian consent plus independent student assent.</summary>
public enum ConsentType
{
    GuardianConsent,
    ChildAssent
}

/// <summary>Who completed a screening questionnaire.</summary>
public enum RespondentType
{
    Child,
    Parent,
    Teacher
}

/// <summary>Explainable screening risk tiers (never a clinical diagnosis).</summary>
public enum RiskLevel
{
    Low = 0,
    Moderate = 1,
    High = 2,
    Critical = 3
}

/// <summary>Counselor triage lifecycle for flagged cases.</summary>
public enum AlertStatus
{
    New,
    Acknowledged,
    InProgress,
    Resolved
}

/// <summary>Human-led follow-up actions recorded by counselors.</summary>
public enum InterventionType
{
    CounselingSession,
    ParentMeeting,
    ExternalReferral
}

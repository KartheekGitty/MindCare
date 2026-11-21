# MindCare — Child Mental Health Surveillance, Assessment & Tracking System

MindCare is a Clean Architecture ASP.NET Core Blazor Server application designed to help schools, parents, and counselors monitor child well-being early and trigger timely human-led interventions.

> **Clinical Disclaimer:** MindCare is a **screening and flagging** tool only. It **never diagnoses** mental health conditions. All seeded clinical cutoffs are placeholders marked `TO BE VALIDATED BY A CLINICIAN`, and questionnaire items are paraphrased placeholders pending publisher licensing verification.

## Architecture
- **MindCare.Domain**: Core entities and enums (zero external dependencies)
- **MindCare.Application**: Consent gatekeeper, ScoringService, explainable RiskEngine, DashboardService, DTOs
- **MindCare.Infrastructure**: EF Core (SQL Server), Identity, AES column encryption, AuditLog interceptor, QuestPDF, ClosedXML, Hangfire, MailKit/Twilio abstractions
- **MindCare.Web**: Blazor Server UI (age-banded 4–9 / 10+), SignalR real-time alerts, Localization (`en`, `hi`, `pa`), Rate Limiting
- **MindCare.Tests**: xUnit + Moq test suite

## Entity Relationship Diagram
```mermaid
erDiagram
    SCHOOL ||--o{ CLASSROOM : contains
    CLASSROOM ||--o{ CHILD : enrolls
    CHILD ||--o{ CONSENT : requires
    CHILD ||--o{ ASSESSMENT : completes
    CHILD ||--o{ MOOD_CHECKIN : logs
    CHILD ||--o{ ALERT : triggers
    QUESTIONNAIRE ||--o{ QUESTION : defines
    ASSESSMENT ||--o{ RESPONSE : captures
    ASSESSMENT ||--o{ ASSESSMENT_SCORE : produces
    ALERT ||--o{ INTERVENTION : initiates
    CHILD ||--o{ CASE_NOTE : has
```

## DPDP Act (2023) & Ethical Privacy Alignment
- **Verifiable Parental Consent (Section 9):** Enforced programmatically via `IConsentService`. Assessments and mood check-ins are blocked unless both `GuardianConsent` and `ChildAssent` are active.
- **Data Minimization & Role Isolation:** Teachers access only `TeacherChildStatusDto` (`NeedsAttention` flag) and never see raw responses or confidential case notes.
- **Anonymized Reporting:** Class and school-level trends are automatically suppressed when fewer than 5 students are present.
- **Column-Level Encryption:** Sensitive fields (`Child.FullName`, `CaseNote.Content`, `MoodCheckin.OptionalNote`) are encrypted at rest via AES-256.
- **Crisis Support:** Persistent "I Need Help Now" button displaying **Tele-MANAS (14416)** and **CHILDLINE (1098)**.

## Quick Start
```powershell
dotnet ef database update -p MindCare.Infrastructure -s MindCare.Web
dotnet test
dotnet run --project MindCare.Web
```
Default Admin Login (dev seed): `admin@mindcare.local` / `Admin@123!`
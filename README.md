# MindCare — Child Mental Health Surveillance, Assessment & Tracking System

MindCare is a Clean Architecture ASP.NET Core Blazor Server application built to help schools, parents, and counselors identify student well-being concerns early and coordinate human-led support.

> **Clinical Disclaimer:** MindCare is a **screening and flagging** tool only. It **never diagnoses** mental health conditions. Seeded clinical cutoffs are placeholders marked `TO BE VALIDATED BY A CLINICIAN`, and questionnaire items are paraphrased placeholders pending publisher licensing verification.

## Clean Architecture Layout
- **`MindCare.Domain`**: Core entities and enums (`School`, `Classroom`, `Child`, `Guardian`, `Consent`, `Questionnaire`, `Assessment`, `MoodCheckin`, `RiskRule`, `Alert`, `Intervention`, `CaseNote`, `AuditLog`, `ResourceItem`). Zero external dependencies.
- **`MindCare.Application`**: Business rules, DTOs, FluentValidation validators, and services:
  - `ConsentService` (DPDP Act Section 9 two-party gatekeeper)
  - `SchoolManagementService` (schools, classrooms, students, guardians, privacy-scoped teacher roster)
  - `ScoringService` (domain totals and reverse-scored items)
  - `RiskEngine` (explainable 3-tier evaluation: Self-Harm -> Critical, Score >= Cutoff -> High, 3-entry declining mood -> Moderate)
  - `AssessmentService` & `MoodCheckinService` (enforce consent/assent and automatically trigger risk evaluation & alerts)
  - `AlertAndInterventionService` (real-time alert triage, interventions, guardian notices, and confidential case notes)
  - `DashboardService` (individual progress, multi-informant Child/Parent/Teacher comparison, and anonymized trends with `< 5` student suppression)
  - `AuditService` (audit trail queries and `Viewed` event tracking)
- **`MindCare.Infrastructure`**: EF Core SQL Server persistence, ASP.NET Core Identity, AES-256 column encryption (`AesEncryptionConverter`), authenticated `AuditSaveChangesInterceptor`, `DbInitializer`, QuestPDF & ClosedXML exports, Hangfire recurring reminder jobs, and email/SMS notification abstractions (`DevEmailSender` / `DevSmsSender`).
- **`MindCare.Web`**: Blazor Server UI, role-based authorization policies, SignalR + in-process `AlertCircuitBus` for live counselor alerts, Chart.js progress & comparison visualizations, localization (`en`, `hi`, `pa`), rate limiting, security headers, and authenticated report export endpoints.
- **`MindCare.Tests`**: xUnit + Moq automated test suite covering consent gatekeeping, scoring, risk rules, mood-trend alerting, multi-informant comparison, teacher privacy isolation, authorization policies, k-anonymity suppression, FluentValidation, encryption, and audit logging.

## Entity Relationship Diagram
```mermaid
erDiagram
    SCHOOL ||--o{ CLASSROOM : contains
    CLASSROOM ||--o{ CHILD : enrolls
    CHILD ||--o{ CHILD_GUARDIAN : links
    GUARDIAN ||--o{ CHILD_GUARDIAN : links
    CHILD ||--o{ CONSENT : requires
    CHILD ||--o{ ASSESSMENT : completes
    CHILD ||--o{ MOOD_CHECKIN : logs
    CHILD ||--o{ ALERT : triggers
    QUESTIONNAIRE ||--o{ QUESTION : defines
    QUESTION ||--o{ QUESTION_OPTION : offers
    ASSESSMENT ||--o{ RESPONSE : captures
    ASSESSMENT ||--o{ ASSESSMENT_SCORE : produces
    ALERT ||--o{ INTERVENTION : initiates
    CHILD ||--o{ CASE_NOTE : has
```

## Role Workflows & Routes
| Role | Primary Pages | Access Boundaries |
| --- | --- | --- |
| **Student (`Child`)** | `/` (Age-Banded Check-In), `/consent`, `/screenings`, `/resources` | Selects a linked student before check-ins or screenings. Each student's screening is saved to that student's record and requires active guardian consent + that student's assent. |
| **Guardian (`Guardian`)** | `/consent`, `/screenings`, `/progress`, `/resources` | Grants/withdraws consent for linked students; selects a student for parent screenings (`SDQ-Parent`, `PSC-17`); views linked-student progress & multi-informant summary. |
| **Teacher (`Teacher`)** | `/teacher/roster`, `/screenings`, `/dashboard/anonymized`, `/resources` | Sees only `HasActiveConsent` and `NeedsAttention` flags—never raw answers, mood notes, or confidential case notes. |
| **Counselor (`Counselor`)** | `/counselor/alerts`, `/progress`, `/dashboard/anonymized`, `/resources` | Live alert queue, status triage, interventions, multi-informant comparison, and AES-encrypted confidential case notes. |
| **Admin (`Admin`)** | `/admin/accounts`, `/admin/audit`, `/counselor/alerts`, `/teacher/roster`, `/dashboard/anonymized`, `/hangfire` | Manages classrooms, enrollment, account provisioning/linking, questionnaire versions, risk thresholds, audit logs, and Hangfire jobs. |

## Privacy & DPDP Act (2023) Alignment
- **Verifiable Parental Consent (Section 9):** `IConsentService` blocks all screenings and mood check-ins unless both a verified linked guardian's consent and the student's own assent are active. Revoking guardian consent cascades to student assent if no other linked guardian holds active consent.
- **No Unconsented Behavioral Monitoring:** No student responses or mood entries are accepted without active two-party consent.
- **K-Anonymity Trend Suppression:** `DashboardService` suppresses average screening scores whenever fewer than 5 distinct students are present in a class or school group.
- **Column-Level AES-256 Encryption:** `Child.FullName`, `CaseNote.Content`, and `MoodCheckin.OptionalNote` are encrypted at rest with a fresh random IV per value. Configure `MindCare__EncryptionKey` outside Development.
- **Audit Logging:** `AuditSaveChangesInterceptor` records `Added`, `Modified`, and `Deleted` changes along with the authenticated actor ID, and `AuditService` / `AlertAndInterventionService` record `Viewed` events on sensitive clinical records.
- **Crisis Support:** Persistent localized "I need help now" button displaying **Tele-MANAS (14416 / 1-800-891-4416)** and **CHILDLINE India (1098)**.

## Known Limitations
- **Clinical Cutoffs & Items:** Questionnaire items (SDQ, PHQ-A, PSC-17, SCARED) are paraphrased placeholders and `RiskRules` thresholds are marked `TO BE VALIDATED BY A CLINICIAN`. Licensing and clinical sign-off are required prior to real-world deployment.
- **Development Notification Channels:** `DevEmailSender` and `DevSmsSender` log messages locally; wire production MailKit SMTP and Twilio providers via `IEmailSender` and `ISmsSender`.
- **Shared Development Prototype Accounts:** The Development-only `student@mindcare.local` account can select all 20 seeded students, and `parent@mindcare.local` is linked to all 20. These shared accounts are for demonstrations only; use individually verified accounts and guardian/student links before any non-development deployment.
- **Target Framework:** Projects target `net10.0` with EF Core `8.0.11` packages to match the installed .NET 10 SDK (`10.0.404`).

## Quick Start
```powershell
dotnet ef database update -p MindCare.Infrastructure -s MindCare.Web
dotnet test MindCare.slnx -m:1
dotnet run --project MindCare.Web
```

### Development Demo Accounts & 1-Click Role URLs (Development Environment Only)
For fast presentations in Development, visit any of these 5 URLs directly (they automatically sign in and open that role's workspace; disabled outside Development):
- `/parent` — **Guardian:** `parent@mindcare.local` / `Parent@123!` (opens `/consent`)
- `/student` — **Student:** `student@mindcare.local` / `Student@123!` (opens `/`)
- `/teacher` — **Teacher:** `teacher@mindcare.local` / `Teacher@123!` (opens `/teacher/roster`)
- `/counselor` — **Counselor:** `counselor@mindcare.local` / `Counselor@123!` (opens `/counselor/alerts`)
- `/admin` — **Admin:** `admin@mindcare.local` / `Admin@123!` (opens `/admin/accounts`)

Before starting outside Development, set strong secrets for `MindCare__InitialAdminPassword` and `MindCare__EncryptionKey`.

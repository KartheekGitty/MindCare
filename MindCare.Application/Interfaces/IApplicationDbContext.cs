using Microsoft.EntityFrameworkCore;
using MindCare.Domain.Entities;

namespace MindCare.Application.Interfaces;

/// <summary>Persistence abstraction implemented by EF Core ApplicationDbContext.</summary>
public interface IApplicationDbContext
{
    DbSet<School> Schools { get; }
    DbSet<Classroom> Classes { get; }
    DbSet<Child> Children { get; }
    DbSet<Guardian> Guardians { get; }
    DbSet<ChildGuardian> ChildGuardians { get; }
    DbSet<Consent> Consents { get; }

    DbSet<Questionnaire> Questionnaires { get; }
    DbSet<Question> Questions { get; }
    DbSet<QuestionOption> QuestionOptions { get; }
    DbSet<Assessment> Assessments { get; }
    DbSet<Response> Responses { get; }
    DbSet<AssessmentScore> AssessmentScores { get; }

    DbSet<MoodCheckin> MoodCheckins { get; }
    DbSet<RiskRule> RiskRules { get; }

    DbSet<Alert> Alerts { get; }
    DbSet<Intervention> Interventions { get; }
    DbSet<CaseNote> CaseNotes { get; }

    DbSet<AuditLog> AuditLogs { get; }
    DbSet<ResourceItem> ResourceItems { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}

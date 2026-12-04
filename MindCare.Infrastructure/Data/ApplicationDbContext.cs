using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using MindCare.Application.Interfaces;
using MindCare.Domain.Entities;
using MindCare.Infrastructure.Security;

namespace MindCare.Infrastructure.Data;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser>, IApplicationDbContext
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    // Organization, Enrollment & Consent
    public DbSet<School> Schools => Set<School>();
    public DbSet<Classroom> Classes => Set<Classroom>();
    public DbSet<Child> Children => Set<Child>();
    public DbSet<Guardian> Guardians => Set<Guardian>();
    public DbSet<ChildGuardian> ChildGuardians => Set<ChildGuardian>();
    public DbSet<Consent> Consents => Set<Consent>();

    // Assessment Engine
    public DbSet<Questionnaire> Questionnaires => Set<Questionnaire>();
    public DbSet<Question> Questions => Set<Question>();
    public DbSet<QuestionOption> QuestionOptions => Set<QuestionOption>();
    public DbSet<Assessment> Assessments => Set<Assessment>();
    public DbSet<Response> Responses => Set<Response>();
    public DbSet<AssessmentScore> AssessmentScores => Set<AssessmentScore>();

    // Mood Monitoring & Risk Rules
    public DbSet<MoodCheckin> MoodCheckins => Set<MoodCheckin>();
    public DbSet<RiskRule> RiskRules => Set<RiskRule>();

    // Clinical Workflow
    public DbSet<Alert> Alerts => Set<Alert>();
    public DbSet<Intervention> Interventions => Set<Intervention>();
    public DbSet<CaseNote> CaseNotes => Set<CaseNote>();

    // Audit Logs & Resources
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<ResourceItem> ResourceItems => Set<ResourceItem>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<ChildGuardian>()
            .HasKey(cg => new { cg.ChildId, cg.GuardianId });

        builder.Entity<ChildGuardian>()
            .HasOne(cg => cg.Child)
            .WithMany(c => c.Guardians)
            .HasForeignKey(cg => cg.ChildId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Entity<ChildGuardian>()
            .HasOne(cg => cg.Guardian)
            .WithMany(g => g.Children)
            .HasForeignKey(cg => cg.GuardianId)
            .OnDelete(DeleteBehavior.Cascade);

        // Restrict prevents multiple cascade paths in SQL Server
        builder.Entity<Child>()
            .HasOne(c => c.School)
            .WithMany()
            .HasForeignKey(c => c.SchoolId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Entity<Child>()
            .HasOne(c => c.Classroom)
            .WithMany(cl => cl.Children)
            .HasForeignKey(c => c.ClassId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Entity<Consent>()
            .HasOne(c => c.Child)
            .WithMany(ch => ch.Consents)
            .HasForeignKey(c => c.ChildId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Entity<Response>()
            .HasOne(r => r.Question)
            .WithMany()
            .HasForeignKey(r => r.QuestionId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Entity<Assessment>()
            .HasOne(a => a.Questionnaire)
            .WithMany()
            .HasForeignKey(a => a.QuestionnaireId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Entity<MoodCheckin>()
            .HasOne(m => m.Child)
            .WithMany()
            .HasForeignKey(m => m.ChildId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Entity<Intervention>()
            .HasOne(i => i.Child)
            .WithMany()
            .HasForeignKey(i => i.ChildId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Entity<Intervention>()
            .HasOne(i => i.Alert)
            .WithMany(a => a.Interventions)
            .HasForeignKey(i => i.AlertId)
            .OnDelete(DeleteBehavior.Cascade);

        // Column-level AES-256 encryption for sensitive PII & clinical text
        var encryptionConverter = new AesEncryptionConverter();
        builder.Entity<Child>().Property(c => c.FullName).HasConversion(encryptionConverter);
        builder.Entity<CaseNote>().Property(n => n.Content).HasConversion(encryptionConverter);
        builder.Entity<MoodCheckin>().Property(m => m.OptionalNote).HasConversion(encryptionConverter!);
    }
}

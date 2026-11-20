using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using MindCare.Domain.Entities;
using MindCare.Application.Interfaces;

namespace MindCare.Infrastructure.Data;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser>, IApplicationDbContext
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<School> Schools => Set<School>();
    public DbSet<Classroom> Classes => Set<Classroom>();
    public DbSet<Child> Children => Set<Child>();
    public DbSet<Guardian> Guardians => Set<Guardian>();
    public DbSet<ChildGuardian> ChildGuardians => Set<ChildGuardian>();
    public DbSet<Consent> Consents => Set<Consent>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // Composite primary key for ChildGuardian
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

        // Prevent multiple cascade paths in SQL Server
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
    }
}
using Microsoft.EntityFrameworkCore;
using MindCare.Domain.Entities;

namespace MindCare.Application.Interfaces;

public interface IApplicationDbContext
{
    DbSet<School> Schools { get; }
    DbSet<Classroom> Classes { get; }
    DbSet<Child> Children { get; }
    DbSet<Guardian> Guardians { get; }
    DbSet<ChildGuardian> ChildGuardians { get; }
    DbSet<Consent> Consents { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using MindCare.Application.Interfaces;
using MindCare.Domain.Entities;

namespace MindCare.Infrastructure.Data;

/// <summary>Automatically records Added, Modified, and Deleted entity changes to AuditLogs.</summary>
public class AuditSaveChangesInterceptor(ICurrentUserService? currentUser = null) : SaveChangesInterceptor
{
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        if (eventData.Context is ApplicationDbContext db)
        {
            var actorId = currentUser?.UserId ?? "System";
            var entries = db.ChangeTracker.Entries()
                .Where(e => e.Entity is not AuditLog &&
                            e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
                .ToList();

            foreach (var entry in entries)
            {
                var entityId = entry.Properties.FirstOrDefault(p => p.Metadata.Name == "Id")?.CurrentValue?.ToString() ?? "N/A";
                db.AuditLogs.Add(new AuditLog
                {
                    UserId = actorId,
                    EntityName = entry.Entity.GetType().Name,
                    EntityId = entityId,
                    Action = entry.State.ToString(),
                    Timestamp = DateTime.UtcNow
                });
            }
        }

        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }
}

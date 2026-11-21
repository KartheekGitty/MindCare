using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using MindCare.Domain.Entities;

namespace MindCare.Infrastructure.Data;

public class AuditSaveChangesInterceptor : SaveChangesInterceptor
{
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        if (eventData.Context is ApplicationDbContext db)
        {
            var entries = db.ChangeTracker.Entries()
                .Where(e => e.Entity is not AuditLog &&
                            e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
                .ToList();

            foreach (var entry in entries)
            {
                var entityId = entry.Properties.FirstOrDefault(p => p.Metadata.Name == "Id")?.CurrentValue?.ToString() ?? "N/A";
                db.AuditLogs.Add(new AuditLog
                {
                    UserId = "SystemOrCurrentUser", // Wire to IHttpContextAccessor in Phase 7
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
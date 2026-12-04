using Microsoft.EntityFrameworkCore;
using MindCare.Application.Interfaces;
using MindCare.Domain.Entities;

namespace MindCare.Application.Services;

public interface IAuditService
{
    Task LogViewAsync(string entityName, string entityId, string? details = null, CancellationToken ct = default);
    Task<List<AuditLog>> QueryLogsAsync(string? entityFilter = null, string? actionFilter = null, int take = 100, CancellationToken ct = default);
}

public class AuditService(IApplicationDbContext db, ICurrentUserService currentUser) : IAuditService
{
    public async Task LogViewAsync(string entityName, string entityId, string? details = null, CancellationToken ct = default)
    {
        db.AuditLogs.Add(new AuditLog
        {
            UserId = currentUser.UserId,
            EntityName = entityName,
            EntityId = entityId,
            Action = "Viewed",
            Timestamp = DateTime.UtcNow,
            Details = details
        });

        await db.SaveChangesAsync(ct);
    }

    public async Task<List<AuditLog>> QueryLogsAsync(
        string? entityFilter = null,
        string? actionFilter = null,
        int take = 100,
        CancellationToken ct = default)
    {
        var query = db.AuditLogs.AsQueryable();

        if (!string.IsNullOrWhiteSpace(entityFilter))
            query = query.Where(l => l.EntityName == entityFilter);

        if (!string.IsNullOrWhiteSpace(actionFilter))
            query = query.Where(l => l.Action == actionFilter);

        return await query
            .OrderByDescending(l => l.Timestamp)
            .Take(take)
            .ToListAsync(ct);
    }
}

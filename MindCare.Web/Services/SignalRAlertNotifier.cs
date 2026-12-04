using Microsoft.AspNetCore.SignalR;
using MindCare.Application.Interfaces;
using MindCare.Domain.Entities;
using MindCare.Web.Hubs;

namespace MindCare.Web.Services;

/// <summary>
/// In-process broadcast bus so Blazor Server circuits receive real-time alert updates
/// without needing unauthenticated loopback SignalR connections.
/// </summary>
public class AlertCircuitBus
{
    public event Func<Alert, Task>? OnAlertRaised;

    public async Task PublishAsync(Alert alert)
    {
        if (OnAlertRaised is null)
            return;

        foreach (var handler in OnAlertRaised.GetInvocationList().Cast<Func<Alert, Task>>())
        {
            await handler(alert);
        }
    }
}

public class SignalRAlertNotifier(
    IHubContext<AlertHub> hubContext,
    AlertCircuitBus circuitBus) : IAlertNotifier
{
    public async Task BroadcastToCounselorsAsync(Alert alert, CancellationToken ct = default)
    {
        await hubContext.Clients.Group("Counselors").SendAsync("ReceiveAlert", new
        {
            alert.Id,
            alert.ChildId,
            RiskLevel = alert.RiskLevel.ToString(),
            alert.IsUrgentSelfHarm,
            alert.ReasonSummary,
            alert.CreatedAt
        }, ct);

        await circuitBus.PublishAsync(alert);
    }
}

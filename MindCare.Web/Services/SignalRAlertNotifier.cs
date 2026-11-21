using Microsoft.AspNetCore.SignalR;
using MindCare.Application.Interfaces;
using MindCare.Domain.Entities;
using MindCare.Web.Hubs;

namespace MindCare.Web.Services;

public class SignalRAlertNotifier(IHubContext<AlertHub> hubContext) : IAlertNotifier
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
    }
}
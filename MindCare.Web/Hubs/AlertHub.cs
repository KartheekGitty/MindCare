using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace MindCare.Web.Hubs;

//[Authorize(Policy = "ClinicalAccess")]
public class AlertHub : Hub
{
    public async Task JoinCounselorGroup() =>
        await Groups.AddToGroupAsync(Context.ConnectionId, "Counselors");
}
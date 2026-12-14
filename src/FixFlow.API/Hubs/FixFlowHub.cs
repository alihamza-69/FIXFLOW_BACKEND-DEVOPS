using FixFlow.Application.DTOs;
using FixFlow.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using System.Security.Claims;

namespace FixFlow.API.Hubs;

[Authorize]
public sealed class FixFlowHub : Hub
{
    public override async Task OnConnectedAsync()
    {
        var userId = Context.User?.FindFirstValue(ClaimTypes.NameIdentifier);
        var role = Context.User?.FindFirstValue(ClaimTypes.Role);

        if (!string.IsNullOrWhiteSpace(userId))
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, $"user:{userId}");
        }

        if (!string.IsNullOrWhiteSpace(role))
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, $"role:{role}");
        }

        await base.OnConnectedAsync();
    }
}

public sealed class SignalRRealtimeNotifier : IRealtimeNotifier
{
    private readonly IHubContext<FixFlowHub> _hub;

    public SignalRRealtimeNotifier(IHubContext<FixFlowHub> hub) => _hub = hub;

    public async Task NotifyRequestCreatedAsync(ServiceRequestDto request, CancellationToken ct = default)
    {
        await _hub.Clients.Groups("role:Administrator", $"user:{request.UserId}")
            .SendAsync("RequestCreated", request, ct);
    }

    public async Task NotifyRequestUpdatedAsync(ServiceRequestDto request, CancellationToken ct = default)
    {
        var groups = new HashSet<string> { "role:Administrator", $"user:{request.UserId}" };
        if (request.AssignedTechnicianId.HasValue)
        {
            groups.Add($"user:{request.AssignedTechnicianId.Value}");
        }

        await _hub.Clients.Groups(groups.ToArray())
            .SendAsync("RequestUpdated", request, ct);
    }

    public async Task NotifyRequestAssignedAsync(ServiceRequestDto request, Guid technicianId, CancellationToken ct = default)
    {
        await _hub.Clients.Groups("role:Administrator", $"user:{request.UserId}", $"user:{technicianId}")
            .SendAsync("RequestAssigned", request, ct);
    }

    public Task NotifyUserAsync(NotificationDto notification, CancellationToken ct = default)
    {
        return _hub.Clients.Group($"user:{notification.UserId}")
            .SendAsync("NotificationReceived", notification, ct);
    }
}

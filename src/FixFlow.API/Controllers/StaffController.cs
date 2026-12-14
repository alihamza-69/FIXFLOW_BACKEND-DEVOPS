using FixFlow.API.Extensions;
using FixFlow.Application.DTOs;
using FixFlow.Application.Services;
using FixFlow.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FixFlow.API.Controllers;

[ApiController]
[Authorize(Roles = "Technician,Administrator")]
public sealed class StaffController : ControllerBase
{
    private readonly ServiceRequestService _requests;

    public StaffController(ServiceRequestService requests) => _requests = requests;

    [HttpGet("api/staff/requests")]
    [HttpGet("api/technician/requests")]
    public async Task<ActionResult<IReadOnlyList<ServiceRequestDto>>> GetAssignedRequests(
        [FromQuery] RequestStatus? status,
        [FromQuery] RequestPriority? priority,
        [FromQuery] string? search,
        CancellationToken ct = default)
    {
        var filter = new RequestFilterDto(status, priority, null, search, "CreatedAt", true);
        var result = await _requests.GetRequestsForUserAsync(User.GetUserId(), User.GetUserRole(), filter, ct);
        return Ok(result);
    }

    [HttpPut("api/staff/requests/{id:guid}/status")]
    [HttpPut("api/technician/requests/{id:guid}/status")]
    public async Task<ActionResult<ServiceRequestDto>> UpdateStatus(Guid id, [FromBody] UpdateRequestStatusDto dto, CancellationToken ct)
    {
        var updated = await _requests.UpdateStatusAsync(id, User.GetUserId(), User.GetUserRole(), dto, ct);
        return Ok(updated);
    }
}

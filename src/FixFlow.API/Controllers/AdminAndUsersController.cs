using FixFlow.API.Extensions;
using FixFlow.Application.DTOs;
using FixFlow.Application.Services;
using FixFlow.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FixFlow.API.Controllers;

[ApiController]
[Route("api/admin")]
[Authorize(Roles = "Administrator")]
public sealed class AdminController : ControllerBase
{
    private readonly ServiceRequestService _requests;

    public AdminController(ServiceRequestService requests) => _requests = requests;

    [HttpGet("requests")]
    public async Task<ActionResult<IReadOnlyList<ServiceRequestDto>>> GetAllRequests(
        [FromQuery] RequestStatus? status,
        [FromQuery] RequestPriority? priority,
        [FromQuery] Guid? categoryId,
        [FromQuery] string? search,
        [FromQuery] string? sortBy = "CreatedAt",
        [FromQuery] bool sortDesc = true,
        CancellationToken ct = default)
    {
        var filter = new RequestFilterDto(status, priority, categoryId, search, sortBy, sortDesc);
        var result = await _requests.GetRequestsForUserAsync(User.GetUserId(), UserRole.Administrator, filter, ct);
        return Ok(result);
    }

    [HttpPut("requests/{id:guid}/assign")]
    public async Task<ActionResult<ServiceRequestDto>> Assign(Guid id, [FromBody] AssignTechnicianDto dto, CancellationToken ct)
    {
        var updated = await _requests.AssignTechnicianAsync(id, User.GetUserId(), dto, ct);
        return Ok(updated);
    }

    [HttpPut("requests/{id:guid}/status")]
    public async Task<ActionResult<ServiceRequestDto>> UpdateStatus(Guid id, [FromBody] UpdateRequestStatusDto dto, CancellationToken ct)
    {
        var updated = await _requests.UpdateStatusAsync(id, User.GetUserId(), UserRole.Administrator, dto, ct);
        return Ok(updated);
    }
}

[ApiController]
[Route("api/users")]
[Authorize(Roles = "Administrator")]
public sealed class UsersController : ControllerBase
{
    private readonly UserService _users;

    public UsersController(UserService users) => _users = users;

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<UserDto>>> GetAll([FromQuery] UserRole? role, CancellationToken ct)
    {
        var users = await _users.GetAllAsync(role, ct);
        return Ok(users);
    }

    [HttpGet("technicians")]
    public async Task<ActionResult<IReadOnlyList<UserDto>>> GetTechnicians(CancellationToken ct)
    {
        var techs = await _users.GetAllAsync(UserRole.Technician, ct);
        return Ok(techs);
    }

    [HttpPut("{id:guid}/status")]
    public async Task<ActionResult<UserDto>> UpdateStatus(Guid id, [FromBody] UpdateUserStatusDto dto, CancellationToken ct)
    {
        var updated = await _users.UpdateStatusAsync(id, dto, ct);
        return Ok(updated);
    }
}

using FixFlow.API.Extensions;
using FixFlow.Application.DTOs;
using FixFlow.Application.Services;
using FixFlow.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FixFlow.API.Controllers;

[ApiController]
[Route("api/requests")]
[Authorize]
public sealed class RequestsController : ControllerBase
{
    private readonly ServiceRequestService _requests;

    public RequestsController(ServiceRequestService requests) => _requests = requests;

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ServiceRequestDto>>> GetAll(
        [FromQuery] RequestStatus? status,
        [FromQuery] RequestPriority? priority,
        [FromQuery] Guid? categoryId,
        [FromQuery] string? search,
        [FromQuery] string? sortBy = "CreatedAt",
        [FromQuery] bool sortDesc = true,
        CancellationToken ct = default)
    {
        var filter = new RequestFilterDto(status, priority, categoryId, search, sortBy, sortDesc);
        var result = await _requests.GetRequestsForUserAsync(User.GetUserId(), User.GetUserRole(), filter, ct);
        return Ok(result);
    }

    [HttpPost]
    public async Task<ActionResult<ServiceRequestDto>> Create([FromBody] CreateServiceRequestDto dto, CancellationToken ct)
    {
        var created = await _requests.CreateAsync(User.GetUserId(), dto, ct);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ServiceRequestDetailDto>> GetById(Guid id, CancellationToken ct)
    {
        var detail = await _requests.GetByIdAsync(id, User.GetUserId(), User.GetUserRole(), ct);
        return Ok(detail);
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ServiceRequestDto>> Update(Guid id, [FromBody] UpdateServiceRequestDto dto, CancellationToken ct)
    {
        var updated = await _requests.UpdateAsync(id, User.GetUserId(), User.GetUserRole(), dto, ct);
        return Ok(updated);
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await _requests.DeleteAsync(id, User.GetUserId(), User.GetUserRole(), ct);
        return NoContent();
    }

    [HttpPost("{id:guid}/updates")]
    public async Task<ActionResult<RequestUpdateDto>> AddUpdate(Guid id, [FromBody] AddRequestUpdateDto dto, CancellationToken ct)
    {
        var update = await _requests.AddUpdateAsync(id, User.GetUserId(), User.GetUserRole(), dto, ct);
        return Created($"/api/requests/{id}/updates", update);
    }

    [HttpGet("{id:guid}/updates")]
    public async Task<ActionResult<IReadOnlyList<RequestUpdateDto>>> GetUpdates(Guid id, CancellationToken ct)
    {
        var updates = await _requests.GetUpdatesAsync(id, User.GetUserId(), User.GetUserRole(), ct);
        return Ok(updates);
    }
}

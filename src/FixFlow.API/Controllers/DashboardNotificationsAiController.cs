using FixFlow.API.Extensions;
using FixFlow.Application.DTOs;
using FixFlow.Application.Interfaces;
using FixFlow.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FixFlow.API.Controllers;

[ApiController]
[Route("api/dashboard")]
[Authorize]
public sealed class DashboardController : ControllerBase
{
    private readonly DashboardService _dashboard;

    public DashboardController(DashboardService dashboard) => _dashboard = dashboard;

    [HttpGet("stats")]
    public async Task<ActionResult<DashboardStatsDto>> GetStats(CancellationToken ct)
    {
        var stats = await _dashboard.GetStatsAsync(User.GetUserId(), User.GetUserRole(), ct);
        return Ok(stats);
    }
}

[ApiController]
[Route("api/notifications")]
[Authorize]
public sealed class NotificationsController : ControllerBase
{
    private readonly NotificationService _notifications;

    public NotificationsController(NotificationService notifications) => _notifications = notifications;

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<NotificationDto>>> GetMine([FromQuery] int take = 30, CancellationToken ct = default)
    {
        var items = await _notifications.GetForUserAsync(User.GetUserId(), take, ct);
        return Ok(items);
    }

    [HttpPut("{id:guid}/read")]
    public async Task<IActionResult> MarkRead(Guid id, CancellationToken ct)
    {
        await _notifications.MarkAsReadAsync(id, User.GetUserId(), ct);
        return NoContent();
    }
}

[ApiController]
[Route("api/ai")]
[Authorize]
public sealed class AiController : ControllerBase
{
    private readonly IRagAiService _ai;

    public AiController(IRagAiService ai) => _ai = ai;

    [HttpPost("ask")]
    public async Task<ActionResult<AiResponseDto>> Ask([FromBody] AiQueryDto query, CancellationToken ct)
    {
        var response = await _ai.AskAsync(User.GetUserId(), User.GetUserRole(), query, ct);
        return Ok(response);
    }

    [HttpPost("documents")]
    [Authorize(Roles = "Administrator")]
    public async Task<ActionResult<object>> Ingest([FromBody] IngestDocumentDto dto, CancellationToken ct)
    {
        var chunks = await _ai.IngestDocumentAsync(dto, ct);
        return Ok(new { title = dto.Title, chunksIndexed = chunks });
    }
}

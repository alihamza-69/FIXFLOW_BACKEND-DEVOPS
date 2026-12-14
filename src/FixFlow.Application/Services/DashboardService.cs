using FixFlow.Application.Common;
using FixFlow.Application.DTOs;
using FixFlow.Application.Interfaces;
using FixFlow.Domain.Enums;

namespace FixFlow.Application.Services;

public sealed class DashboardService
{
    private readonly IServiceRequestRepository _requests;
    private readonly IUserRepository _users;
    private readonly ICacheService _cache;

    public DashboardService(
        IServiceRequestRepository requests,
        IUserRepository users,
        ICacheService cache)
    {
        _requests = requests;
        _users = users;
        _cache = cache;
    }

    public Task<DashboardStatsDto> GetStatsAsync(Guid currentUserId, UserRole role, CancellationToken ct = default)
    {
        var scopeKey = role == UserRole.Administrator
            ? "admin"
            : $"{role.ToString().ToLowerInvariant()}:{currentUserId}";

        return _cache.GetOrCreateAsync(
            CacheKeys.DashboardStats(scopeKey),
            CacheKeys.DashboardStatsTtl,
            async token =>
            {
                Guid? requesterId = role == UserRole.Requester ? currentUserId : null;
                Guid? techId = role == UserRole.Technician ? currentUserId : null;

                var list = await _requests.GetAllAsync(requesterId, techId, ct: token);
                var technicians = await _users.GetAllAsync(UserRole.Technician, token);
                var activeTechs = technicians.Count(t => t.IsActive);

                var total = list.Count;
                var pending = list.Count(r => r.Status == RequestStatus.Pending);
                var assigned = list.Count(r => r.Status == RequestStatus.Assigned);
                var inProgress = list.Count(r => r.Status == RequestStatus.InProgress);
                var resolved = list.Count(r => r.Status == RequestStatus.Resolved);
                var closed = list.Count(r => r.Status == RequestStatus.Closed);
                var critical = list.Count(r => r.Priority == RequestPriority.Critical && r.Status != RequestStatus.Closed);
                var resolutionRate = total == 0
                    ? 0
                    : Math.Round(((double)(resolved + closed) / total) * 100.0, 1);

                var byCategory = list
                    .GroupBy(r => r.Category?.Name ?? "Uncategorized")
                    .Select(g => new CategoryStatDto(g.Key, g.Count()))
                    .OrderByDescending(x => x.Count)
                    .ToList();

                var byStatus = Enum.GetValues<RequestStatus>()
                    .Select(s => new StatusStatDto(s, FormatStatus(s), list.Count(r => r.Status == s)))
                    .ToList();

                var byPriority = Enum.GetValues<RequestPriority>()
                    .Select(p => new PriorityStatDto(p, p.ToString(), list.Count(r => r.Priority == p)))
                    .ToList();

                return new DashboardStatsDto(
                    total,
                    pending,
                    assigned,
                    inProgress,
                    resolved,
                    closed,
                    critical,
                    activeTechs,
                    resolutionRate,
                    byCategory,
                    byStatus,
                    byPriority,
                    DateTime.UtcNow);
            },
            ct);
    }

    private static string FormatStatus(RequestStatus status) => status switch
    {
        RequestStatus.InProgress => "In Progress",
        _ => status.ToString()
    };
}

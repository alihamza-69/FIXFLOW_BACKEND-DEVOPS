using FixFlow.Application.DTOs;
using FixFlow.Application.Interfaces;
using FixFlow.Domain.Exceptions;

namespace FixFlow.Application.Services;

public sealed class NotificationService
{
    private readonly INotificationRepository _notifications;

    public NotificationService(INotificationRepository notifications)
    {
        _notifications = notifications;
    }

    public async Task<IReadOnlyList<NotificationDto>> GetForUserAsync(Guid userId, int take = 30, CancellationToken ct = default)
    {
        var items = await _notifications.GetForUserAsync(userId, take, ct);
        return items.Select(n => new NotificationDto(
            n.Id, n.UserId, n.RequestId, n.Title, n.Message, n.IsRead, n.CreatedAt)).ToList();
    }

    public async Task MarkAsReadAsync(Guid notificationId, Guid userId, CancellationToken ct = default)
    {
        var item = await _notifications.GetByIdAsync(notificationId, ct)
            ?? throw new NotFoundException("Notification not found.");
        if (item.UserId != userId)
            throw new ForbiddenException("Cannot modify another user's notification.");

        item.IsRead = true;
        await _notifications.UpdateAsync(item, ct);
    }
}

using System.Text.Json;
using System.Threading.Channels;
using FixFlow.Application.DTOs;
using FixFlow.Application.Interfaces;
using FixFlow.Domain.Entities;
using FixFlow.Domain.Enums;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace FixFlow.Infrastructure.Background;

public sealed class ChannelBackgroundTaskQueue : IBackgroundTaskQueue
{
    private readonly Channel<BackgroundJobWorkItem> _channel;

    public ChannelBackgroundTaskQueue(int capacity = 500)
    {
        var options = new BoundedChannelOptions(capacity)
        {
            FullMode = BoundedChannelFullMode.Wait,
            SingleReader = true,
            SingleWriter = false
        };
        _channel = Channel.CreateBounded<BackgroundJobWorkItem>(options);
    }

    public ValueTask EnqueueAsync(BackgroundJobWorkItem workItem, CancellationToken ct = default)
        => _channel.Writer.WriteAsync(workItem, ct);

    public IAsyncEnumerable<BackgroundJobWorkItem> DequeueAllAsync(CancellationToken ct)
        => _channel.Reader.ReadAllAsync(ct);
}

/// <summary>
/// Processes queued notification and background jobs asynchronously with persistence and exponential retry.
/// </summary>
public sealed class NotificationQueueBackgroundService : BackgroundService
{
    private const int MaxRetries = 3;
    private readonly IBackgroundTaskQueue _queue;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<NotificationQueueBackgroundService> _logger;

    public NotificationQueueBackgroundService(
        IBackgroundTaskQueue queue,
        IServiceScopeFactory scopeFactory,
        ILogger<NotificationQueueBackgroundService> logger)
    {
        _queue = queue;
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var item in _queue.DequeueAllAsync(stoppingToken))
        {
            await ProcessWithRetryAsync(item, stoppingToken);
        }
    }

    private async Task ProcessWithRetryAsync(BackgroundJobWorkItem workItem, CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var notifications = scope.ServiceProvider.GetRequiredService<INotificationRepository>();
        var realtime = scope.ServiceProvider.GetRequiredService<IRealtimeNotifier>();

        var queueRecord = new NotificationQueueItem
        {
            JobType = workItem.JobType,
            PayloadJson = JsonSerializer.Serialize(workItem),
            Status = QueueJobStatus.Processing,
            RetryCount = 0,
            CreatedAt = DateTime.UtcNow
        };

        try
        {
            await notifications.AddQueueItemAsync(queueRecord, ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not persist queue item audit record for {JobType}.", workItem.JobType);
        }

        for (var attempt = 1; attempt <= MaxRetries; attempt++)
        {
            try
            {
                if (workItem.TargetUserId.HasValue)
                {
                    var notification = new Notification
                    {
                        UserId = workItem.TargetUserId.Value,
                        RequestId = workItem.RequestId,
                        Title = workItem.Title,
                        Message = workItem.Message,
                        IsRead = false,
                        CreatedAt = DateTime.UtcNow
                    };

                    await notifications.AddAsync(notification, ct);
                    await realtime.NotifyUserAsync(new NotificationDto(
                        notification.Id,
                        notification.UserId,
                        notification.RequestId,
                        notification.Title,
                        notification.Message,
                        notification.IsRead,
                        notification.CreatedAt), ct);
                }

                queueRecord.Status = QueueJobStatus.Completed;
                queueRecord.ProcessedAt = DateTime.UtcNow;
                await SafeUpdateQueueRecordAsync(notifications, queueRecord, ct);
                return;
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                queueRecord.RetryCount = attempt;
                queueRecord.LastError = ex.Message;
                _logger.LogWarning(ex, "Background job {JobType} failed on attempt {Attempt}/{MaxRetries}.",
                    workItem.JobType, attempt, MaxRetries);

                if (attempt == MaxRetries)
                {
                    queueRecord.Status = QueueJobStatus.Failed;
                    queueRecord.ProcessedAt = DateTime.UtcNow;
                    await SafeUpdateQueueRecordAsync(notifications, queueRecord, ct);
                }
                else
                {
                    await Task.Delay(TimeSpan.FromMilliseconds(250 * attempt), ct);
                }
            }
        }
    }

    private async Task SafeUpdateQueueRecordAsync(
        INotificationRepository repo,
        NotificationQueueItem item,
        CancellationToken ct)
    {
        try
        {
            await repo.UpdateQueueItemAsync(item, ct);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Skipping queue record status update.");
        }
    }
}

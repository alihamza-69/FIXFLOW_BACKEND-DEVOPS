using FixFlow.Domain.Enums;

namespace FixFlow.Domain.Entities;

public class NotificationQueueItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string JobType { get; set; } = string.Empty;
    public string PayloadJson { get; set; } = string.Empty;
    public QueueJobStatus Status { get; set; } = QueueJobStatus.Pending;
    public int RetryCount { get; set; }
    public string? LastError { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ProcessedAt { get; set; }
}

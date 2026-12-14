namespace FixFlow.Domain.Enums;

/// <summary>
/// Mandatory 5-stage FixFlow workflow: Pending -> Assigned -> InProgress -> Resolved -> Closed.
/// </summary>
public enum RequestStatus
{
    Pending = 1,
    Assigned = 2,
    InProgress = 3,
    Resolved = 4,
    Closed = 5
}

public enum QueueJobStatus
{
    Pending = 0,
    Processing = 1,
    Completed = 2,
    Failed = 3
}

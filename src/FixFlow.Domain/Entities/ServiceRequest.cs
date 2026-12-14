using FixFlow.Domain.Enums;

namespace FixFlow.Domain.Entities;

public class ServiceRequest
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public Guid CategoryId { get; set; }
    public Guid? AssignedTechnicianId { get; set; }

    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public RequestPriority Priority { get; set; } = RequestPriority.Medium;
    public RequestStatus Status { get; set; } = RequestStatus.Pending;
    public string? ResolutionDetails { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public User? Requester { get; set; }
    public Category? Category { get; set; }
    public User? AssignedTechnician { get; set; }
    public ICollection<StaffAssignment> Assignments { get; set; } = [];
    public ICollection<RequestUpdate> Updates { get; set; } = [];
}

using FixFlow.Domain.Enums;

namespace FixFlow.Domain.Entities;

public class User
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public UserRole Role { get; set; } = UserRole.Requester;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<ServiceRequest> SubmittedRequests { get; set; } = [];
    public ICollection<ServiceRequest> AssignedRequests { get; set; } = [];
    public ICollection<StaffAssignment> StaffAssignments { get; set; } = [];
    public ICollection<RequestUpdate> RequestUpdates { get; set; } = [];
    public ICollection<Notification> Notifications { get; set; } = [];
}

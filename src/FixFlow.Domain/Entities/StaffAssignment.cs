namespace FixFlow.Domain.Entities;

public class StaffAssignment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid RequestId { get; set; }
    public Guid StaffId { get; set; }
    public Guid? AssignedById { get; set; }
    public string? Notes { get; set; }
    public DateTime AssignedAt { get; set; } = DateTime.UtcNow;

    public ServiceRequest? Request { get; set; }
    public User? Staff { get; set; }
    public User? AssignedBy { get; set; }
}

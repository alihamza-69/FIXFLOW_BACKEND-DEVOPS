using FixFlow.Domain.Enums;

namespace FixFlow.Domain.Entities;

public class RequestUpdate
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid RequestId { get; set; }
    public Guid StaffId { get; set; }
    public RequestStatus Status { get; set; }
    public string Remarks { get; set; } = string.Empty;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public ServiceRequest? Request { get; set; }
    public User? Staff { get; set; }
}

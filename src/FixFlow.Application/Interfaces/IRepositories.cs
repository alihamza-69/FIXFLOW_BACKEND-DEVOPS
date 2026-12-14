using FixFlow.Domain.Entities;
using FixFlow.Domain.Enums;

namespace FixFlow.Application.Interfaces;

public interface IUserRepository
{
    Task<User?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<User?> GetByEmailAsync(string email, CancellationToken ct = default);
    Task<IReadOnlyList<User>> GetAllAsync(UserRole? roleFilter = null, CancellationToken ct = default);
    Task<User> AddAsync(User user, CancellationToken ct = default);
    Task UpdateAsync(User user, CancellationToken ct = default);
}

public interface ICategoryRepository
{
    Task<Category?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<Category?> GetByNameAsync(string name, CancellationToken ct = default);
    Task<IReadOnlyList<Category>> GetAllAsync(bool includeInactive = false, CancellationToken ct = default);
    Task<Category> AddAsync(Category category, CancellationToken ct = default);
    Task UpdateAsync(Category category, CancellationToken ct = default);
}

public interface IServiceRequestRepository
{
    Task<ServiceRequest?> GetByIdWithDetailsAsync(Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<ServiceRequest>> GetAllAsync(
        Guid? requesterId = null,
        Guid? assignedTechnicianId = null,
        RequestStatus? status = null,
        RequestPriority? priority = null,
        Guid? categoryId = null,
        string? search = null,
        CancellationToken ct = default);
    Task<ServiceRequest> AddAsync(ServiceRequest request, CancellationToken ct = default);
    Task UpdateAsync(ServiceRequest request, CancellationToken ct = default);
    Task DeleteAsync(ServiceRequest request, CancellationToken ct = default);
    Task AddAssignmentAsync(StaffAssignment assignment, CancellationToken ct = default);
    Task AddUpdateAsync(RequestUpdate update, CancellationToken ct = default);
    Task<IReadOnlyList<RequestUpdate>> GetUpdatesForRequestAsync(Guid requestId, CancellationToken ct = default);
}

public interface INotificationRepository
{
    Task<IReadOnlyList<Notification>> GetForUserAsync(Guid userId, int take = 30, CancellationToken ct = default);
    Task<Notification?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task AddAsync(Notification notification, CancellationToken ct = default);
    Task UpdateAsync(Notification notification, CancellationToken ct = default);
    Task AddQueueItemAsync(NotificationQueueItem item, CancellationToken ct = default);
    Task UpdateQueueItemAsync(NotificationQueueItem item, CancellationToken ct = default);
}

public interface IKnowledgeRepository
{
    Task<IReadOnlyList<KnowledgeDocument>> GetAllAsync(CancellationToken ct = default);
    Task AddRangeAsync(IEnumerable<KnowledgeDocument> documents, CancellationToken ct = default);
    Task DeleteByTitleAsync(string title, CancellationToken ct = default);
}

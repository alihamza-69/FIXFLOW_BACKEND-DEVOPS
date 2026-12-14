using FixFlow.Application.Interfaces;
using FixFlow.Domain.Entities;
using FixFlow.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace FixFlow.Infrastructure.Persistence.Repositories;

public sealed class UserRepository : IUserRepository
{
    private readonly FixFlowDbContext _db;

    public UserRepository(FixFlowDbContext db) => _db = db;

    public Task<User?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => _db.Users.FirstOrDefaultAsync(u => u.Id == id, ct);

    public Task<User?> GetByEmailAsync(string email, CancellationToken ct = default)
        => _db.Users.FirstOrDefaultAsync(u => u.Email == email, ct);

    public async Task<IReadOnlyList<User>> GetAllAsync(UserRole? roleFilter = null, CancellationToken ct = default)
    {
        var query = _db.Users.AsNoTracking().AsQueryable();
        if (roleFilter.HasValue)
            query = query.Where(u => u.Role == roleFilter.Value);
        return await query.OrderBy(u => u.Name).ToListAsync(ct);
    }

    public async Task<User> AddAsync(User user, CancellationToken ct = default)
    {
        _db.Users.Add(user);
        await _db.SaveChangesAsync(ct);
        return user;
    }

    public async Task UpdateAsync(User user, CancellationToken ct = default)
    {
        _db.Users.Update(user);
        await _db.SaveChangesAsync(ct);
    }
}

public sealed class CategoryRepository : ICategoryRepository
{
    private readonly FixFlowDbContext _db;

    public CategoryRepository(FixFlowDbContext db) => _db = db;

    public Task<Category?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => _db.Categories.FirstOrDefaultAsync(c => c.Id == id, ct);

    public Task<Category?> GetByNameAsync(string name, CancellationToken ct = default)
        => _db.Categories.FirstOrDefaultAsync(c => c.Name.ToLower() == name.ToLower(), ct);

    public async Task<IReadOnlyList<Category>> GetAllAsync(bool includeInactive = false, CancellationToken ct = default)
    {
        var query = _db.Categories.AsNoTracking().AsQueryable();
        if (!includeInactive)
            query = query.Where(c => c.IsActive);
        return await query.OrderBy(c => c.Name).ToListAsync(ct);
    }

    public async Task<Category> AddAsync(Category category, CancellationToken ct = default)
    {
        _db.Categories.Add(category);
        await _db.SaveChangesAsync(ct);
        return category;
    }

    public async Task UpdateAsync(Category category, CancellationToken ct = default)
    {
        _db.Categories.Update(category);
        await _db.SaveChangesAsync(ct);
    }
}

public sealed class ServiceRequestRepository : IServiceRequestRepository
{
    private readonly FixFlowDbContext _db;

    public ServiceRequestRepository(FixFlowDbContext db) => _db = db;

    public Task<ServiceRequest?> GetByIdWithDetailsAsync(Guid id, CancellationToken ct = default)
        => _db.Requests
            .Include(r => r.Requester)
            .Include(r => r.Category)
            .Include(r => r.AssignedTechnician)
            .Include(r => r.Assignments).ThenInclude(a => a.Staff)
            .Include(r => r.Assignments).ThenInclude(a => a.AssignedBy)
            .Include(r => r.Updates).ThenInclude(u => u.Staff)
            .FirstOrDefaultAsync(r => r.Id == id, ct);

    public async Task<IReadOnlyList<ServiceRequest>> GetAllAsync(
        Guid? requesterId = null,
        Guid? assignedTechnicianId = null,
        RequestStatus? status = null,
        RequestPriority? priority = null,
        Guid? categoryId = null,
        string? search = null,
        CancellationToken ct = default)
    {
        var query = _db.Requests
            .AsNoTracking()
            .Include(r => r.Requester)
            .Include(r => r.Category)
            .Include(r => r.AssignedTechnician)
            .AsQueryable();

        if (requesterId.HasValue)
            query = query.Where(r => r.UserId == requesterId.Value);

        if (assignedTechnicianId.HasValue)
            query = query.Where(r => r.AssignedTechnicianId == assignedTechnicianId.Value);

        if (status.HasValue)
            query = query.Where(r => r.Status == status.Value);

        if (priority.HasValue)
            query = query.Where(r => r.Priority == priority.Value);

        if (categoryId.HasValue)
            query = query.Where(r => r.CategoryId == categoryId.Value);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(r =>
                r.Title.ToLower().Contains(term) ||
                r.Description.ToLower().Contains(term));
        }

        return await query.OrderByDescending(r => r.CreatedAt).ToListAsync(ct);
    }

    public async Task<ServiceRequest> AddAsync(ServiceRequest request, CancellationToken ct = default)
    {
        _db.Requests.Add(request);
        await _db.SaveChangesAsync(ct);
        return request;
    }

    public async Task UpdateAsync(ServiceRequest request, CancellationToken ct = default)
    {
        _db.Requests.Update(request);
        await _db.SaveChangesAsync(ct);
    }

    public async Task DeleteAsync(ServiceRequest request, CancellationToken ct = default)
    {
        _db.Requests.Remove(request);
        await _db.SaveChangesAsync(ct);
    }

    public async Task AddAssignmentAsync(StaffAssignment assignment, CancellationToken ct = default)
    {
        _db.StaffAssignments.Add(assignment);
        await _db.SaveChangesAsync(ct);
    }

    public async Task AddUpdateAsync(RequestUpdate update, CancellationToken ct = default)
    {
        _db.RequestUpdates.Add(update);
        await _db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<RequestUpdate>> GetUpdatesForRequestAsync(Guid requestId, CancellationToken ct = default)
        => await _db.RequestUpdates
            .AsNoTracking()
            .Include(u => u.Staff)
            .Where(u => u.RequestId == requestId)
            .OrderByDescending(u => u.UpdatedAt)
            .ToListAsync(ct);
}

public sealed class NotificationRepository : INotificationRepository
{
    private readonly FixFlowDbContext _db;

    public NotificationRepository(FixFlowDbContext db) => _db = db;

    public async Task<IReadOnlyList<Notification>> GetForUserAsync(Guid userId, int take = 30, CancellationToken ct = default)
        => await _db.Notifications
            .AsNoTracking()
            .Where(n => n.UserId == userId)
            .OrderByDescending(n => n.CreatedAt)
            .Take(take)
            .ToListAsync(ct);

    public Task<Notification?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => _db.Notifications.FirstOrDefaultAsync(n => n.Id == id, ct);

    public async Task AddAsync(Notification notification, CancellationToken ct = default)
    {
        _db.Notifications.Add(notification);
        await _db.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(Notification notification, CancellationToken ct = default)
    {
        _db.Notifications.Update(notification);
        await _db.SaveChangesAsync(ct);
    }

    public async Task AddQueueItemAsync(NotificationQueueItem item, CancellationToken ct = default)
    {
        _db.NotificationQueueItems.Add(item);
        await _db.SaveChangesAsync(ct);
    }

    public async Task UpdateQueueItemAsync(NotificationQueueItem item, CancellationToken ct = default)
    {
        _db.NotificationQueueItems.Update(item);
        await _db.SaveChangesAsync(ct);
    }
}

public sealed class KnowledgeRepository : IKnowledgeRepository
{
    private readonly FixFlowDbContext _db;

    public KnowledgeRepository(FixFlowDbContext db) => _db = db;

    public async Task<IReadOnlyList<KnowledgeDocument>> GetAllAsync(CancellationToken ct = default)
        => await _db.KnowledgeDocuments.AsNoTracking().ToListAsync(ct);

    public async Task AddRangeAsync(IEnumerable<KnowledgeDocument> documents, CancellationToken ct = default)
    {
        _db.KnowledgeDocuments.AddRange(documents);
        await _db.SaveChangesAsync(ct);
    }

    public async Task DeleteByTitleAsync(string title, CancellationToken ct = default)
    {
        var existing = await _db.KnowledgeDocuments.Where(d => d.Title == title).ToListAsync(ct);
        if (existing.Count > 0)
        {
            _db.KnowledgeDocuments.RemoveRange(existing);
            await _db.SaveChangesAsync(ct);
        }
    }
}

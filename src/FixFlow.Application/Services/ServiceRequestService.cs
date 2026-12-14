using FixFlow.Application.Common;
using FixFlow.Application.DTOs;
using FixFlow.Application.Interfaces;
using FixFlow.Domain.Entities;
using FixFlow.Domain.Enums;
using FixFlow.Domain.Exceptions;
using FixFlow.Domain.Rules;

namespace FixFlow.Application.Services;

public sealed class ServiceRequestService
{
    private readonly IServiceRequestRepository _requests;
    private readonly ICategoryRepository _categories;
    private readonly IUserRepository _users;
    private readonly ICacheService _cache;
    private readonly IBackgroundTaskQueue _queue;
    private readonly IRealtimeNotifier _realtime;

    public ServiceRequestService(
        IServiceRequestRepository requests,
        ICategoryRepository categories,
        IUserRepository users,
        ICacheService cache,
        IBackgroundTaskQueue queue,
        IRealtimeNotifier realtime)
    {
        _requests = requests;
        _categories = categories;
        _users = users;
        _cache = cache;
        _queue = queue;
        _realtime = realtime;
    }

    public async Task<IReadOnlyList<ServiceRequestDto>> GetRequestsForUserAsync(
        Guid currentUserId,
        UserRole role,
        RequestFilterDto? filter = null,
        CancellationToken ct = default)
    {
        Guid? requesterId = role == UserRole.Requester ? currentUserId : null;
        Guid? techId = role == UserRole.Technician ? currentUserId : null;

        var items = await _requests.GetAllAsync(
            requesterId,
            techId,
            filter?.Status,
            filter?.Priority,
            filter?.CategoryId,
            filter?.Search,
            ct);

        IEnumerable<ServiceRequest> ordered = (filter?.SortBy?.ToLowerInvariant(), filter?.SortDesc ?? true) switch
        {
            ("priority", true) => items.OrderByDescending(r => r.Priority).ThenByDescending(r => r.CreatedAt),
            ("priority", false) => items.OrderBy(r => r.Priority).ThenBy(r => r.CreatedAt),
            ("status", true) => items.OrderByDescending(r => r.Status).ThenByDescending(r => r.CreatedAt),
            ("status", false) => items.OrderBy(r => r.Status).ThenBy(r => r.CreatedAt),
            ("createdat", false) => items.OrderBy(r => r.CreatedAt),
            _ => items.OrderByDescending(r => r.CreatedAt)
        };

        return ordered.Select(ToDto).ToList();
    }

    public async Task<ServiceRequestDetailDto> GetByIdAsync(
        Guid id,
        Guid currentUserId,
        UserRole role,
        CancellationToken ct = default)
    {
        var request = await _requests.GetByIdWithDetailsAsync(id, ct)
            ?? throw new NotFoundException($"Service request {id} not found.");

        EnsureCanView(request, currentUserId, role);

        var assignments = request.Assignments
            .OrderByDescending(a => a.AssignedAt)
            .Select(a => new StaffAssignmentDto(
                a.Id,
                a.RequestId,
                a.StaffId,
                a.Staff?.Name ?? "Technician",
                a.AssignedById,
                a.AssignedBy?.Name,
                a.Notes,
                a.AssignedAt))
            .ToList();

        var updates = request.Updates
            .OrderByDescending(u => u.UpdatedAt)
            .Select(u => new RequestUpdateDto(
                u.Id,
                u.RequestId,
                u.StaffId,
                u.Staff?.Name ?? "System",
                u.Status,
                u.Remarks,
                u.UpdatedAt))
            .ToList();

        return new ServiceRequestDetailDto(ToDto(request), assignments, updates);
    }

    public async Task<ServiceRequestDto> CreateAsync(
        Guid requesterId,
        CreateServiceRequestDto dto,
        CancellationToken ct = default)
    {
        var category = await _categories.GetByIdAsync(dto.CategoryId, ct)
            ?? throw new NotFoundException("Selected category does not exist.");

        if (!category.IsActive)
            throw new DomainException("Selected category is inactive.");

        var requester = await _users.GetByIdAsync(requesterId, ct)
            ?? throw new NotFoundException("Requester account not found.");

        var entity = new ServiceRequest
        {
            UserId = requesterId,
            CategoryId = category.Id,
            Title = dto.Title.Trim(),
            Description = dto.Description.Trim(),
            Priority = dto.Priority,
            Status = RequestStatus.Pending,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            Requester = requester,
            Category = category
        };

        await _requests.AddAsync(entity, ct);
        await _requests.AddUpdateAsync(new RequestUpdate
        {
            RequestId = entity.Id,
            StaffId = requesterId,
            Status = RequestStatus.Pending,
            Remarks = "Service request submitted.",
            UpdatedAt = DateTime.UtcNow
        }, ct);

        _cache.RemoveByPrefix(CacheKeys.DashboardStatsPrefix);

        var resultDto = ToDto(entity);
        await _realtime.NotifyRequestCreatedAsync(resultDto, ct);
        await _queue.EnqueueAsync(new BackgroundJobWorkItem(
            "RequestCreatedNotification",
            requesterId,
            entity.Id,
            "Request Submitted",
            $"Your request '{entity.Title}' has been submitted with priority {entity.Priority}."), ct);

        return resultDto;
    }

    public async Task<ServiceRequestDto> UpdateAsync(
        Guid id,
        Guid currentUserId,
        UserRole role,
        UpdateServiceRequestDto dto,
        CancellationToken ct = default)
    {
        var entity = await _requests.GetByIdWithDetailsAsync(id, ct)
            ?? throw new NotFoundException($"Service request {id} not found.");

        if (role == UserRole.Requester)
        {
            if (entity.UserId != currentUserId)
                throw new ForbiddenException("You can only edit your own requests.");
            if (entity.Status != RequestStatus.Pending)
                throw new DomainException("Requests can only be edited while Pending.");
        }
        else if (role != UserRole.Administrator)
        {
            throw new ForbiddenException("Technicians cannot alter request core details.");
        }

        var category = await _categories.GetByIdAsync(dto.CategoryId, ct)
            ?? throw new NotFoundException("Category not found.");

        entity.Title = dto.Title.Trim();
        entity.Description = dto.Description.Trim();
        entity.CategoryId = category.Id;
        entity.Category = category;
        entity.Priority = dto.Priority;
        entity.UpdatedAt = DateTime.UtcNow;

        await _requests.UpdateAsync(entity, ct);
        _cache.RemoveByPrefix(CacheKeys.DashboardStatsPrefix);

        var resultDto = ToDto(entity);
        await _realtime.NotifyRequestUpdatedAsync(resultDto, ct);
        return resultDto;
    }

    public async Task DeleteAsync(Guid id, Guid currentUserId, UserRole role, CancellationToken ct = default)
    {
        var entity = await _requests.GetByIdWithDetailsAsync(id, ct)
            ?? throw new NotFoundException($"Service request {id} not found.");

        if (role == UserRole.Requester)
        {
            if (entity.UserId != currentUserId)
                throw new ForbiddenException("You can only delete your own requests.");
            if (entity.Status != RequestStatus.Pending)
                throw new DomainException("Only Pending requests can be deleted.");
        }
        else if (role != UserRole.Administrator)
        {
            throw new ForbiddenException("You are not authorized to delete requests.");
        }

        await _requests.DeleteAsync(entity, ct);
        _cache.RemoveByPrefix(CacheKeys.DashboardStatsPrefix);
    }

    public async Task<ServiceRequestDto> AssignTechnicianAsync(
        Guid requestId,
        Guid adminId,
        AssignTechnicianDto dto,
        CancellationToken ct = default)
    {
        var entity = await _requests.GetByIdWithDetailsAsync(requestId, ct)
            ?? throw new NotFoundException($"Service request {requestId} not found.");

        var technician = await _users.GetByIdAsync(dto.TechnicianId, ct)
            ?? throw new NotFoundException("Selected technician not found.");

        if (technician.Role != UserRole.Technician || !technician.IsActive)
            throw new DomainException("Selected user must be an active Technician.");

        RequestWorkflowRules.EnsureValidTransition(entity.Status, RequestStatus.Assigned, UserRole.Administrator);

        entity.AssignedTechnicianId = technician.Id;
        entity.AssignedTechnician = technician;
        entity.Status = RequestStatus.Assigned;
        entity.UpdatedAt = DateTime.UtcNow;

        await _requests.UpdateAsync(entity, ct);
        await _requests.AddAssignmentAsync(new StaffAssignment
        {
            RequestId = entity.Id,
            StaffId = technician.Id,
            AssignedById = adminId,
            Notes = dto.Notes?.Trim(),
            AssignedAt = DateTime.UtcNow
        }, ct);

        await _requests.AddUpdateAsync(new RequestUpdate
        {
            RequestId = entity.Id,
            StaffId = adminId,
            Status = RequestStatus.Assigned,
            Remarks = string.IsNullOrWhiteSpace(dto.Notes)
                ? $"Assigned to {technician.Name}."
                : $"Assigned to {technician.Name}: {dto.Notes.Trim()}",
            UpdatedAt = DateTime.UtcNow
        }, ct);

        _cache.RemoveByPrefix(CacheKeys.DashboardStatsPrefix);

        var resultDto = ToDto(entity);
        await _realtime.NotifyRequestAssignedAsync(resultDto, technician.Id, ct);
        await _queue.EnqueueAsync(new BackgroundJobWorkItem(
            "TechnicianAssignedNotification",
            technician.Id,
            entity.Id,
            "New Request Assigned",
            $"You have been assigned '{entity.Title}' ({entity.Priority})."), ct);
        await _queue.EnqueueAsync(new BackgroundJobWorkItem(
            "RequesterStatusNotification",
            entity.UserId,
            entity.Id,
            "Technician Assigned",
            $"Your request '{entity.Title}' has been assigned to {technician.Name}."), ct);

        return resultDto;
    }

    public async Task<ServiceRequestDto> UpdateStatusAsync(
        Guid requestId,
        Guid actorId,
        UserRole actorRole,
        UpdateRequestStatusDto dto,
        CancellationToken ct = default)
    {
        var entity = await _requests.GetByIdWithDetailsAsync(requestId, ct)
            ?? throw new NotFoundException($"Service request {requestId} not found.");

        if (actorRole == UserRole.Technician && entity.AssignedTechnicianId != actorId)
            throw new ForbiddenException("Technicians can only update requests assigned to them.");

        if (actorRole == UserRole.Requester && entity.UserId != actorId)
            throw new ForbiddenException("You can only update status on your own requests.");

        RequestWorkflowRules.EnsureValidTransition(entity.Status, dto.Status, actorRole);

        entity.Status = dto.Status;
        if (dto.Status == RequestStatus.Resolved && !string.IsNullOrWhiteSpace(dto.ResolutionDetails))
        {
            entity.ResolutionDetails = dto.ResolutionDetails.Trim();
        }
        entity.UpdatedAt = DateTime.UtcNow;

        await _requests.UpdateAsync(entity, ct);
        await _requests.AddUpdateAsync(new RequestUpdate
        {
            RequestId = entity.Id,
            StaffId = actorId,
            Status = dto.Status,
            Remarks = string.IsNullOrWhiteSpace(dto.Remarks)
                ? $"Status changed to {dto.Status}."
                : dto.Remarks.Trim(),
            UpdatedAt = DateTime.UtcNow
        }, ct);

        _cache.RemoveByPrefix(CacheKeys.DashboardStatsPrefix);

        var resultDto = ToDto(entity);
        await _realtime.NotifyRequestUpdatedAsync(resultDto, ct);
        await _queue.EnqueueAsync(new BackgroundJobWorkItem(
            "StatusChangedNotification",
            entity.UserId,
            entity.Id,
            $"Request {dto.Status}",
            $"Request '{entity.Title}' is now {dto.Status}."), ct);

        return resultDto;
    }

    public async Task<RequestUpdateDto> AddUpdateAsync(
        Guid requestId,
        Guid actorId,
        UserRole actorRole,
        AddRequestUpdateDto dto,
        CancellationToken ct = default)
    {
        var entity = await _requests.GetByIdWithDetailsAsync(requestId, ct)
            ?? throw new NotFoundException($"Service request {requestId} not found.");

        EnsureCanView(entity, actorId, actorRole);

        var targetStatus = entity.Status;
        if (dto.Status.HasValue && dto.Status.Value != entity.Status)
        {
            if (actorRole == UserRole.Technician && entity.AssignedTechnicianId != actorId)
                throw new ForbiddenException("Only the assigned technician can transition this request.");

            RequestWorkflowRules.EnsureValidTransition(entity.Status, dto.Status.Value, actorRole);
            entity.Status = dto.Status.Value;
            targetStatus = dto.Status.Value;
        }

        if (!string.IsNullOrWhiteSpace(dto.ResolutionDetails) && actorRole != UserRole.Requester)
        {
            entity.ResolutionDetails = dto.ResolutionDetails.Trim();
        }

        entity.UpdatedAt = DateTime.UtcNow;
        await _requests.UpdateAsync(entity, ct);

        var actor = await _users.GetByIdAsync(actorId, ct);
        var update = new RequestUpdate
        {
            RequestId = entity.Id,
            StaffId = actorId,
            Status = targetStatus,
            Remarks = dto.Remarks.Trim(),
            UpdatedAt = DateTime.UtcNow
        };
        await _requests.AddUpdateAsync(update, ct);
        _cache.RemoveByPrefix(CacheKeys.DashboardStatsPrefix);

        var resultDto = ToDto(entity);
        await _realtime.NotifyRequestUpdatedAsync(resultDto, ct);
        await _queue.EnqueueAsync(new BackgroundJobWorkItem(
            "RemarkAddedNotification",
            entity.UserId,
            entity.Id,
            "New Request Update",
            $"{actor?.Name ?? "Staff"} added an update to '{entity.Title}': {update.Remarks}"), ct);

        return new RequestUpdateDto(
            update.Id,
            update.RequestId,
            update.StaffId,
            actor?.Name ?? "User",
            update.Status,
            update.Remarks,
            update.UpdatedAt);
    }

    public async Task<IReadOnlyList<RequestUpdateDto>> GetUpdatesAsync(
        Guid requestId,
        Guid currentUserId,
        UserRole role,
        CancellationToken ct = default)
    {
        var entity = await _requests.GetByIdWithDetailsAsync(requestId, ct)
            ?? throw new NotFoundException($"Service request {requestId} not found.");
        EnsureCanView(entity, currentUserId, role);

        var updates = await _requests.GetUpdatesForRequestAsync(requestId, ct);
        return updates
            .OrderByDescending(u => u.UpdatedAt)
            .Select(u => new RequestUpdateDto(
                u.Id,
                u.RequestId,
                u.StaffId,
                u.Staff?.Name ?? "User",
                u.Status,
                u.Remarks,
                u.UpdatedAt))
            .ToList();
    }

    private static void EnsureCanView(ServiceRequest request, Guid userId, UserRole role)
    {
        if (role == UserRole.Administrator) return;
        if (role == UserRole.Requester && request.UserId == userId) return;
        if (role == UserRole.Technician && request.AssignedTechnicianId == userId) return;
        throw new ForbiddenException("You do not have permission to access this request.");
    }

    public static ServiceRequestDto ToDto(ServiceRequest r) => new(
        r.Id,
        r.UserId,
        r.Requester?.Name ?? "Requester",
        r.CategoryId,
        r.Category?.Name ?? "General",
        r.AssignedTechnicianId,
        r.AssignedTechnician?.Name,
        r.Title,
        r.Description,
        r.Priority,
        r.Status,
        r.ResolutionDetails,
        r.CreatedAt,
        r.UpdatedAt);
}

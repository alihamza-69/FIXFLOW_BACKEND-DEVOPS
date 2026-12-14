using FixFlow.Application.DTOs;
using FixFlow.Domain.Entities;
using FixFlow.Domain.Enums;

namespace FixFlow.Application.Interfaces;

public interface IPasswordHasher
{
    string Hash(string password);
    bool Verify(string password, string passwordHash);
}

public interface IJwtTokenGenerator
{
    (string Token, DateTime ExpiresAtUtc) GenerateToken(User user);
}

public interface ICacheService
{
    Task<T> GetOrCreateAsync<T>(string key, TimeSpan ttl, Func<CancellationToken, Task<T>> factory, CancellationToken ct = default);
    void Remove(string key);
    void RemoveByPrefix(string prefix);
}

public record BackgroundJobWorkItem(
    string JobType,
    Guid? TargetUserId,
    Guid? RequestId,
    string Title,
    string Message,
    int Attempt = 0);

public interface IBackgroundTaskQueue
{
    ValueTask EnqueueAsync(BackgroundJobWorkItem workItem, CancellationToken ct = default);
    IAsyncEnumerable<BackgroundJobWorkItem> DequeueAllAsync(CancellationToken ct);
}

public interface IRealtimeNotifier
{
    Task NotifyRequestCreatedAsync(ServiceRequestDto request, CancellationToken ct = default);
    Task NotifyRequestUpdatedAsync(ServiceRequestDto request, CancellationToken ct = default);
    Task NotifyRequestAssignedAsync(ServiceRequestDto request, Guid technicianId, CancellationToken ct = default);
    Task NotifyUserAsync(NotificationDto notification, CancellationToken ct = default);
}

public interface IRagAiService
{
    Task<AiResponseDto> AskAsync(Guid currentUserId, UserRole currentUserRole, AiQueryDto query, CancellationToken ct = default);
    Task<int> IngestDocumentAsync(IngestDocumentDto document, CancellationToken ct = default);
    Task EnsureSeedDocumentsIndexedAsync(CancellationToken ct = default);
}

public interface ILocalOfflineStore
{
    Task InitializeAsync(CancellationToken ct = default);
    Task SaveRequestsAsync(IEnumerable<ServiceRequestDto> requests, CancellationToken ct = default);
    Task<IReadOnlyList<ServiceRequestDto>> GetRequestsAsync(CancellationToken ct = default);
    Task SaveRequestDetailAsync(ServiceRequestDetailDto detail, CancellationToken ct = default);
    Task<ServiceRequestDetailDto?> GetRequestDetailAsync(Guid requestId, CancellationToken ct = default);
    Task SaveCategoriesAsync(IEnumerable<CategoryDto> categories, CancellationToken ct = default);
    Task<IReadOnlyList<CategoryDto>> GetCategoriesAsync(CancellationToken ct = default);
    Task EnqueueOfflineRequestAsync(CreateServiceRequestDto pendingRequest, CancellationToken ct = default);
    Task<IReadOnlyList<(long LocalId, CreateServiceRequestDto Payload)>> GetPendingOfflineRequestsAsync(CancellationToken ct = default);
    Task RemovePendingOfflineRequestAsync(long localId, CancellationToken ct = default);
    Task<DateTime?> GetLastSyncTimeUtcAsync(CancellationToken ct = default);
}

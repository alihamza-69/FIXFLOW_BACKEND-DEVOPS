using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using FixFlow.Application.DTOs;
using FixFlow.Application.Interfaces;

namespace FixFlow.SharedUI.Services;

public interface IFixFlowApiClient
{
    Task<AuthResponseDto> LoginAsync(LoginRequestDto dto, CancellationToken ct = default);
    Task<AuthResponseDto> RegisterAsync(RegisterRequestDto dto, CancellationToken ct = default);
    Task<IReadOnlyList<CategoryDto>> GetCategoriesAsync(bool includeInactive = false, CancellationToken ct = default);
    Task<CategoryDto> CreateCategoryAsync(CreateCategoryDto dto, CancellationToken ct = default);
    Task<CategoryDto> UpdateCategoryAsync(Guid id, UpdateCategoryDto dto, CancellationToken ct = default);
    Task<IReadOnlyList<ServiceRequestDto>> GetRequestsAsync(RequestFilterDto? filter = null, CancellationToken ct = default);
    Task<ServiceRequestDetailDto?> GetRequestDetailAsync(Guid id, CancellationToken ct = default);
    Task<ServiceRequestDto?> CreateRequestAsync(CreateServiceRequestDto dto, CancellationToken ct = default);
    Task<ServiceRequestDto> AssignTechnicianAsync(Guid requestId, AssignTechnicianDto dto, CancellationToken ct = default);
    Task<ServiceRequestDto> UpdateStatusAsync(Guid requestId, UpdateRequestStatusDto dto, bool asAdmin = false, CancellationToken ct = default);
    Task<RequestUpdateDto> AddUpdateAsync(Guid requestId, AddRequestUpdateDto dto, CancellationToken ct = default);
    Task DeleteRequestAsync(Guid requestId, CancellationToken ct = default);
    Task<DashboardStatsDto> GetDashboardStatsAsync(CancellationToken ct = default);
    Task<IReadOnlyList<UserDto>> GetUsersAsync(CancellationToken ct = default);
    Task<IReadOnlyList<UserDto>> GetTechniciansAsync(CancellationToken ct = default);
    Task<UserDto> UpdateUserStatusAsync(Guid id, UpdateUserStatusDto dto, CancellationToken ct = default);
    Task<IReadOnlyList<NotificationDto>> GetNotificationsAsync(CancellationToken ct = default);
    Task MarkNotificationReadAsync(Guid id, CancellationToken ct = default);
    Task<AiResponseDto> AskAiAsync(AiQueryDto query, CancellationToken ct = default);
    Task<int> SyncPendingOfflineRequestsAsync(CancellationToken ct = default);
    Task<int> GetPendingOfflineCountAsync(CancellationToken ct = default);
}

public sealed class FixFlowApiClient : IFixFlowApiClient
{
    private readonly HttpClient _http;
    private readonly FixFlowSessionState _session;
    private readonly ILocalOfflineStore? _offlineStore;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    public FixFlowApiClient(
        HttpClient http,
        FixFlowSessionState session,
        ILocalOfflineStore? offlineStore = null)
    {
        _http = http;
        _session = session;
        _offlineStore = offlineStore;
    }

    public async Task<AuthResponseDto> LoginAsync(LoginRequestDto dto, CancellationToken ct = default)
    {
        var response = await _http.PostAsJsonAsync("api/auth/login", dto, JsonOptions, ct);
        await EnsureSuccessAsync(response, ct);
        var auth = (await response.Content.ReadFromJsonAsync<AuthResponseDto>(JsonOptions, ct))!;
        _session.SetSession(auth);
        _session.SetOffline(false);
        return auth;
    }

    public async Task<AuthResponseDto> RegisterAsync(RegisterRequestDto dto, CancellationToken ct = default)
    {
        var response = await _http.PostAsJsonAsync("api/auth/register", dto, JsonOptions, ct);
        await EnsureSuccessAsync(response, ct);
        var auth = (await response.Content.ReadFromJsonAsync<AuthResponseDto>(JsonOptions, ct))!;
        _session.SetSession(auth);
        _session.SetOffline(false);
        return auth;
    }

    public async Task<IReadOnlyList<CategoryDto>> GetCategoriesAsync(bool includeInactive = false, CancellationToken ct = default)
    {
        try
        {
            AttachBearer();
            var list = await _http.GetFromJsonAsync<List<CategoryDto>>($"api/categories?includeInactive={includeInactive}", JsonOptions, ct) ?? [];
            _session.SetOffline(false);
            if (_offlineStore is not null && !includeInactive)
            {
                await _offlineStore.InitializeAsync(ct);
                await _offlineStore.SaveCategoriesAsync(list, ct);
            }
            return list;
        }
        catch (HttpRequestException) when (_offlineStore is not null)
        {
            await _offlineStore.InitializeAsync(ct);
            _session.SetOffline(true, await _offlineStore.GetLastSyncTimeUtcAsync(ct));
            return await _offlineStore.GetCategoriesAsync(ct);
        }
    }

    public async Task<CategoryDto> CreateCategoryAsync(CreateCategoryDto dto, CancellationToken ct = default)
    {
        AttachBearer();
        var response = await _http.PostAsJsonAsync("api/categories", dto, JsonOptions, ct);
        await EnsureSuccessAsync(response, ct);
        return (await response.Content.ReadFromJsonAsync<CategoryDto>(JsonOptions, ct))!;
    }

    public async Task<CategoryDto> UpdateCategoryAsync(Guid id, UpdateCategoryDto dto, CancellationToken ct = default)
    {
        AttachBearer();
        var response = await _http.PutAsJsonAsync($"api/categories/{id}", dto, JsonOptions, ct);
        await EnsureSuccessAsync(response, ct);
        return (await response.Content.ReadFromJsonAsync<CategoryDto>(JsonOptions, ct))!;
    }

    public async Task<IReadOnlyList<ServiceRequestDto>> GetRequestsAsync(RequestFilterDto? filter = null, CancellationToken ct = default)
    {
        try
        {
            AttachBearer();
            var queryParts = new List<string>();
            if (filter?.Status is not null) queryParts.Add($"status={filter.Status}");
            if (filter?.Priority is not null) queryParts.Add($"priority={filter.Priority}");
            if (filter?.CategoryId is not null) queryParts.Add($"categoryId={filter.CategoryId}");
            if (!string.IsNullOrWhiteSpace(filter?.Search)) queryParts.Add($"search={Uri.EscapeDataString(filter.Search)}");
            if (!string.IsNullOrWhiteSpace(filter?.SortBy)) queryParts.Add($"sortBy={filter.SortBy}");
            if (filter is not null) queryParts.Add($"sortDesc={filter.SortDesc}");

            var url = queryParts.Count == 0 ? "api/requests" : $"api/requests?{string.Join('&', queryParts)}";
            var list = await _http.GetFromJsonAsync<List<ServiceRequestDto>>(url, JsonOptions, ct) ?? [];

            _session.SetOffline(false, DateTime.UtcNow);
            if (_offlineStore is not null && filter is null)
            {
                await _offlineStore.InitializeAsync(ct);
                await _offlineStore.SaveRequestsAsync(list, ct);
            }
            return list;
        }
        catch (HttpRequestException) when (_offlineStore is not null)
        {
            await _offlineStore.InitializeAsync(ct);
            _session.SetOffline(true, await _offlineStore.GetLastSyncTimeUtcAsync(ct));
            return await _offlineStore.GetRequestsAsync(ct);
        }
    }

    public async Task<ServiceRequestDetailDto?> GetRequestDetailAsync(Guid id, CancellationToken ct = default)
    {
        try
        {
            AttachBearer();
            var detail = await _http.GetFromJsonAsync<ServiceRequestDetailDto>($"api/requests/{id}", JsonOptions, ct);
            _session.SetOffline(false);
            if (detail is not null && _offlineStore is not null)
            {
                await _offlineStore.InitializeAsync(ct);
                await _offlineStore.SaveRequestDetailAsync(detail, ct);
            }
            return detail;
        }
        catch (HttpRequestException) when (_offlineStore is not null)
        {
            await _offlineStore.InitializeAsync(ct);
            _session.SetOffline(true, await _offlineStore.GetLastSyncTimeUtcAsync(ct));
            return await _offlineStore.GetRequestDetailAsync(id, ct);
        }
    }

    public async Task<ServiceRequestDto?> CreateRequestAsync(CreateServiceRequestDto dto, CancellationToken ct = default)
    {
        try
        {
            AttachBearer();
            var response = await _http.PostAsJsonAsync("api/requests", dto, JsonOptions, ct);
            await EnsureSuccessAsync(response, ct);
            _session.SetOffline(false);
            return await response.Content.ReadFromJsonAsync<ServiceRequestDto>(JsonOptions, ct);
        }
        catch (HttpRequestException) when (_offlineStore is not null)
        {
            await _offlineStore.InitializeAsync(ct);
            await _offlineStore.EnqueueOfflineRequestAsync(dto, ct);
            _session.SetOffline(true, await _offlineStore.GetLastSyncTimeUtcAsync(ct));
            return null;
        }
    }

    public async Task<ServiceRequestDto> AssignTechnicianAsync(Guid requestId, AssignTechnicianDto dto, CancellationToken ct = default)
    {
        AttachBearer();
        var response = await _http.PutAsJsonAsync($"api/admin/requests/{requestId}/assign", dto, JsonOptions, ct);
        await EnsureSuccessAsync(response, ct);
        return (await response.Content.ReadFromJsonAsync<ServiceRequestDto>(JsonOptions, ct))!;
    }

    public async Task<ServiceRequestDto> UpdateStatusAsync(Guid requestId, UpdateRequestStatusDto dto, bool asAdmin = false, CancellationToken ct = default)
    {
        AttachBearer();
        var route = asAdmin ? $"api/admin/requests/{requestId}/status" : $"api/staff/requests/{requestId}/status";
        var response = await _http.PutAsJsonAsync(route, dto, JsonOptions, ct);
        await EnsureSuccessAsync(response, ct);
        return (await response.Content.ReadFromJsonAsync<ServiceRequestDto>(JsonOptions, ct))!;
    }

    public async Task<RequestUpdateDto> AddUpdateAsync(Guid requestId, AddRequestUpdateDto dto, CancellationToken ct = default)
    {
        AttachBearer();
        var response = await _http.PostAsJsonAsync($"api/requests/{requestId}/updates", dto, JsonOptions, ct);
        await EnsureSuccessAsync(response, ct);
        return (await response.Content.ReadFromJsonAsync<RequestUpdateDto>(JsonOptions, ct))!;
    }

    public async Task DeleteRequestAsync(Guid requestId, CancellationToken ct = default)
    {
        AttachBearer();
        var response = await _http.DeleteAsync($"api/requests/{requestId}", ct);
        await EnsureSuccessAsync(response, ct);
    }

    public async Task<DashboardStatsDto> GetDashboardStatsAsync(CancellationToken ct = default)
    {
        AttachBearer();
        return (await _http.GetFromJsonAsync<DashboardStatsDto>("api/dashboard/stats", JsonOptions, ct))!;
    }

    public async Task<IReadOnlyList<UserDto>> GetUsersAsync(CancellationToken ct = default)
    {
        AttachBearer();
        return await _http.GetFromJsonAsync<List<UserDto>>("api/users", JsonOptions, ct) ?? [];
    }

    public async Task<IReadOnlyList<UserDto>> GetTechniciansAsync(CancellationToken ct = default)
    {
        AttachBearer();
        return await _http.GetFromJsonAsync<List<UserDto>>("api/users/technicians", JsonOptions, ct) ?? [];
    }

    public async Task<UserDto> UpdateUserStatusAsync(Guid id, UpdateUserStatusDto dto, CancellationToken ct = default)
    {
        AttachBearer();
        var response = await _http.PutAsJsonAsync($"api/users/{id}/status", dto, JsonOptions, ct);
        await EnsureSuccessAsync(response, ct);
        return (await response.Content.ReadFromJsonAsync<UserDto>(JsonOptions, ct))!;
    }

    public async Task<IReadOnlyList<NotificationDto>> GetNotificationsAsync(CancellationToken ct = default)
    {
        AttachBearer();
        var list = await _http.GetFromJsonAsync<List<NotificationDto>>("api/notifications", JsonOptions, ct) ?? [];
        _session.SetUnreadCount(list.Count(n => !n.IsRead));
        return list;
    }

    public async Task MarkNotificationReadAsync(Guid id, CancellationToken ct = default)
    {
        AttachBearer();
        var response = await _http.PutAsync($"api/notifications/{id}/read", null, ct);
        await EnsureSuccessAsync(response, ct);
    }

    public async Task<AiResponseDto> AskAiAsync(AiQueryDto query, CancellationToken ct = default)
    {
        AttachBearer();
        var response = await _http.PostAsJsonAsync("api/ai/ask", query, JsonOptions, ct);
        await EnsureSuccessAsync(response, ct);
        return (await response.Content.ReadFromJsonAsync<AiResponseDto>(JsonOptions, ct))!;
    }

    public async Task<int> SyncPendingOfflineRequestsAsync(CancellationToken ct = default)
    {
        if (_offlineStore is null) return 0;
        await _offlineStore.InitializeAsync(ct);
        var pending = await _offlineStore.GetPendingOfflineRequestsAsync(ct);
        var synced = 0;

        AttachBearer();
        foreach (var (localId, payload) in pending)
        {
            var response = await _http.PostAsJsonAsync("api/requests", payload, JsonOptions, ct);
            if (response.IsSuccessStatusCode)
            {
                await _offlineStore.RemovePendingOfflineRequestAsync(localId, ct);
                synced++;
            }
        }

        await GetRequestsAsync(null, ct);
        return synced;
    }

    public async Task<int> GetPendingOfflineCountAsync(CancellationToken ct = default)
    {
        if (_offlineStore is null) return 0;
        await _offlineStore.InitializeAsync(ct);
        var pending = await _offlineStore.GetPendingOfflineRequestsAsync(ct);
        return pending.Count;
    }

    private void AttachBearer()
    {
        if (!string.IsNullOrWhiteSpace(_session.Token))
        {
            _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _session.Token);
        }
        else
        {
            _http.DefaultRequestHeaders.Authorization = null;
        }
    }

    private static async Task EnsureSuccessAsync(HttpResponseMessage response, CancellationToken ct)
    {
        if (response.IsSuccessStatusCode) return;
        var body = await response.Content.ReadAsStringAsync(ct);
        try
        {
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.TryGetProperty("detail", out var detail))
            {
                throw new InvalidOperationException(detail.GetString() ?? $"Request failed ({(int)response.StatusCode}).");
            }
        }
        catch (JsonException) { }
        throw new InvalidOperationException(string.IsNullOrWhiteSpace(body)
            ? $"HTTP {(int)response.StatusCode} {response.ReasonPhrase}"
            : body);
    }
}

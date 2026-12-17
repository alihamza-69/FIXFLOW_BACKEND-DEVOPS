using System.Net;
using System.Text;
using System.Text.Json;
using FixFlow.Application.DTOs;
using FixFlow.Application.Interfaces;
using FixFlow.Domain.Enums;
using FixFlow.Infrastructure.Background;
using FixFlow.Infrastructure.Persistence;
using FixFlow.Infrastructure.Persistence.Repositories;
using FixFlow.SharedUI.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace FixFlow.Tests;

public sealed class ClientAndQueueTests
{
    [Fact]
    public async Task ApiClient_Clears_Session_On_401_And_Does_Not_Mask_With_Offline_Cache()
    {
        var session = new FixFlowSessionState();
        session.SetSession(new AuthResponseDto(
            "expired-jwt",
            DateTime.UtcNow.AddHours(1),
            new UserDto(Guid.NewGuid(), "User", "user@fixflow.edu.pk", UserRole.Requester, true, DateTime.UtcNow)));

        var fakeOffline = new FakeOfflineStore();
        var handler = new StubHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.Unauthorized)
        {
            Content = new StringContent(
                """{"title":"Unauthorized","status":401,"detail":"Authentication required."}""",
                Encoding.UTF8,
                "application/problem+json")
        });

        var http = new HttpClient(handler) { BaseAddress = new Uri("http://localhost:5080/") };
        var client = new FixFlowApiClient(http, session, fakeOffline);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => client.GetRequestsAsync());
        Assert.Contains("Authentication required", ex.Message);
        Assert.False(session.IsAuthenticated);
    }

    [Fact]
    public async Task ApiClient_Falls_Back_To_Offline_Store_When_Network_Unreachable()
    {
        var session = new FixFlowSessionState();
        var fakeOffline = new FakeOfflineStore();
        await fakeOffline.SaveRequestsAsync([
            new ServiceRequestDto(
                Guid.NewGuid(), Guid.NewGuid(), "Ayesha", Guid.NewGuid(), "IT Support",
                null, null, "Cached Request", "Loaded without internet",
                RequestPriority.High, RequestStatus.Pending, null, DateTime.UtcNow, DateTime.UtcNow)
        ]);

        var handler = new StubHttpHandler(_ => throw new HttpRequestException("Connection refused"));
        var http = new HttpClient(handler) { BaseAddress = new Uri("http://localhost:5080/") };
        var client = new FixFlowApiClient(http, session, fakeOffline);

        var cached = await client.GetRequestsAsync();
        Assert.Single(cached);
        Assert.Equal("Cached Request", cached[0].Title);
        Assert.True(session.IsOffline);
    }

    [Fact]
    public async Task BackgroundQueue_Processes_Notification_And_Persists_Completed_Audit()
    {
        await using var conn = new SqliteConnection("DataSource=:memory:");
        await conn.OpenAsync();

        var services = new ServiceCollection();
        services.AddDbContext<FixFlowDbContext>(o => o.UseSqlite(conn));
        services.AddScoped<INotificationRepository, NotificationRepository>();
        services.AddSingleton<IRealtimeNotifier, NoopRealtimeNotifier>();
        await using var sp = services.BuildServiceProvider();

        Guid userId;
        using (var scope = sp.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<FixFlowDbContext>();
            await db.Database.EnsureCreatedAsync();
            var u = new FixFlow.Domain.Entities.User
            {
                Name = "Queue User",
                Email = "queue@fixflow.edu.pk",
                PasswordHash = "hash",
                Role = UserRole.Requester
            };
            db.Users.Add(u);
            await db.SaveChangesAsync();
            userId = u.Id;
        }

        var queue = new ChannelBackgroundTaskQueue();
        var worker = new NotificationQueueBackgroundService(
            queue,
            sp.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<NotificationQueueBackgroundService>.Instance);

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        await worker.StartAsync(cts.Token);

        await queue.EnqueueAsync(new BackgroundJobWorkItem(
            "TestNotification", userId, null, "Hello", "Background notification processed"), cts.Token);

        // Wait briefly for the Channel consumer to persist the notification
        for (var i = 0; i < 20; i++)
        {
            using var checkScope = sp.CreateScope();
            var db = checkScope.ServiceProvider.GetRequiredService<FixFlowDbContext>();
            if (await db.Notifications.AnyAsync(cts.Token)) break;
            await Task.Delay(50, cts.Token);
        }

        await worker.StopAsync(CancellationToken.None);

        using var verifyScope = sp.CreateScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<FixFlowDbContext>();
        var saved = await verifyDb.Notifications.ToListAsync();
        var queueAudits = await verifyDb.NotificationQueueItems.ToListAsync();

        Assert.Single(saved);
        Assert.Equal("Hello", saved[0].Title);
        Assert.Single(queueAudits);
        Assert.Equal(QueueJobStatus.Completed, queueAudits[0].Status);
    }

    private sealed class StubHttpHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(responder(request));
    }

    private sealed class NoopRealtimeNotifier : IRealtimeNotifier
    {
        public Task NotifyRequestCreatedAsync(ServiceRequestDto request, CancellationToken ct = default) => Task.CompletedTask;
        public Task NotifyRequestUpdatedAsync(ServiceRequestDto request, CancellationToken ct = default) => Task.CompletedTask;
        public Task NotifyRequestAssignedAsync(ServiceRequestDto request, Guid technicianId, CancellationToken ct = default) => Task.CompletedTask;
        public Task NotifyUserAsync(NotificationDto notification, CancellationToken ct = default) => Task.CompletedTask;
    }

    private sealed class FakeOfflineStore : ILocalOfflineStore
    {
        private List<ServiceRequestDto> _requests = [];
        private List<CategoryDto> _categories = [];
        private readonly Dictionary<Guid, ServiceRequestDetailDto> _details = [];
        private readonly List<(long, CreateServiceRequestDto)> _pending = [];

        public Task InitializeAsync(CancellationToken ct = default) => Task.CompletedTask;
        public Task SaveRequestsAsync(IEnumerable<ServiceRequestDto> requests, CancellationToken ct = default) { _requests = requests.ToList(); return Task.CompletedTask; }
        public Task<IReadOnlyList<ServiceRequestDto>> GetRequestsAsync(CancellationToken ct = default) => Task.FromResult<IReadOnlyList<ServiceRequestDto>>(_requests);
        public Task SaveRequestDetailAsync(ServiceRequestDetailDto detail, CancellationToken ct = default) { _details[detail.Request.Id] = detail; return Task.CompletedTask; }
        public Task<ServiceRequestDetailDto?> GetRequestDetailAsync(Guid requestId, CancellationToken ct = default) => Task.FromResult(_details.GetValueOrDefault(requestId));
        public Task SaveCategoriesAsync(IEnumerable<CategoryDto> categories, CancellationToken ct = default) { _categories = categories.ToList(); return Task.CompletedTask; }
        public Task<IReadOnlyList<CategoryDto>> GetCategoriesAsync(CancellationToken ct = default) => Task.FromResult<IReadOnlyList<CategoryDto>>(_categories);
        public Task EnqueueOfflineRequestAsync(CreateServiceRequestDto pendingRequest, CancellationToken ct = default) { _pending.Add((_pending.Count + 1, pendingRequest)); return Task.CompletedTask; }
        public Task<IReadOnlyList<(long LocalId, CreateServiceRequestDto Payload)>> GetPendingOfflineRequestsAsync(CancellationToken ct = default) => Task.FromResult<IReadOnlyList<(long, CreateServiceRequestDto)>>(_pending);
        public Task RemovePendingOfflineRequestAsync(long localId, CancellationToken ct = default) { _pending.RemoveAll(x => x.Item1 == localId); return Task.CompletedTask; }
        public Task<DateTime?> GetLastSyncTimeUtcAsync(CancellationToken ct = default) => Task.FromResult<DateTime?>(DateTime.UtcNow);
    }
}

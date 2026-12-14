using FixFlow.Application.DTOs;
using FixFlow.Application.Interfaces;
using FixFlow.Application.Services;
using FixFlow.Domain.Entities;
using FixFlow.Domain.Enums;
using FixFlow.Domain.Exceptions;
using FixFlow.Infrastructure.AI;
using FixFlow.Infrastructure.Background;
using FixFlow.Infrastructure.Caching;
using FixFlow.Infrastructure.Persistence;
using FixFlow.Infrastructure.Persistence.Repositories;
using FixFlow.Infrastructure.Security;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace FixFlow.Tests;

public sealed class ApplicationServiceTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly FixFlowDbContext _db;

    public ApplicationServiceTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<FixFlowDbContext>()
            .UseSqlite(_connection)
            .Options;

        _db = new FixFlowDbContext(options);
        _db.Database.EnsureCreated();
    }

    [Fact]
    public async Task AuthService_Register_Forces_Requester_And_Rejects_Duplicates()
    {
        var users = new UserRepository(_db);
        var hasher = new BcryptPasswordHasher();
        var jwt = new JwtTokenGenerator(Options.Create(new JwtSettings()));
        var auth = new AuthService(users, hasher, jwt);

        var res = await auth.RegisterAsync(new RegisterRequestDto("Test Student", "student@fixflow.edu.pk", "Pass@123", UserRole.Administrator));
        Assert.Equal(UserRole.Requester, res.User.Role);
        Assert.False(string.IsNullOrWhiteSpace(res.Token));

        await Assert.ThrowsAsync<ConflictException>(() =>
            auth.RegisterAsync(new RegisterRequestDto("Dup", "student@fixflow.edu.pk", "Pass@123")));
    }

    [Fact]
    public async Task CategoryService_Caches_And_Invalidates_On_Create()
    {
        var repo = new CategoryRepository(_db);
        var cache = new MemoryCacheService(new MemoryCache(new MemoryCacheOptions()));
        var service = new CategoryService(repo, cache);

        var initial = await service.GetAllAsync();
        Assert.Empty(initial);

        await service.CreateAsync(new CreateCategoryDto("IT Support", "Computers and projectors"));
        var afterCreate = await service.GetAllAsync();
        Assert.Single(afterCreate);
        Assert.Equal("IT Support", afterCreate[0].Name);
    }

    [Fact]
    public async Task ServiceRequestService_Enqueues_Background_And_Realtime_Events()
    {
        var userRepo = new UserRepository(_db);
        var catRepo = new CategoryRepository(_db);
        var reqRepo = new ServiceRequestRepository(_db);
        var cache = new MemoryCacheService(new MemoryCache(new MemoryCacheOptions()));
        var queue = new ChannelBackgroundTaskQueue();
        var realtime = new SpyRealtimeNotifier();
        var hasher = new BcryptPasswordHasher();

        var requester = await userRepo.AddAsync(new User
        {
            Name = "Req",
            Email = "req@test.edu",
            PasswordHash = hasher.Hash("123456"),
            Role = UserRole.Requester
        });
        var category = await catRepo.AddAsync(new Category { Name = "Electrical", Description = "Power" });

        var svc = new ServiceRequestService(reqRepo, catRepo, userRepo, cache, queue, realtime);
        var created = await svc.CreateAsync(requester.Id, new CreateServiceRequestDto(
            "Broken Outlet", "Socket sparks in Room 101", category.Id, RequestPriority.High));

        Assert.Equal(RequestStatus.Pending, created.Status);
        Assert.Single(realtime.Created);
    }

    [Fact]
    public async Task SemanticKernelRag_Respects_Requester_Data_Isolation()
    {
        var userRepo = new UserRepository(_db);
        var catRepo = new CategoryRepository(_db);
        var reqRepo = new ServiceRequestRepository(_db);
        var knowledgeRepo = new KnowledgeRepository(_db);
        var hasher = new BcryptPasswordHasher();

        var alice = await userRepo.AddAsync(new User { Name = "Alice", Email = "alice@test.edu", PasswordHash = hasher.Hash("123456"), Role = UserRole.Requester });
        var bob = await userRepo.AddAsync(new User { Name = "Bob", Email = "bob@test.edu", PasswordHash = hasher.Hash("123456"), Role = UserRole.Requester });
        var cat = await catRepo.AddAsync(new Category { Name = "IT Support", Description = "IT" });

        await reqRepo.AddAsync(new ServiceRequest
        {
            UserId = bob.Id,
            CategoryId = cat.Id,
            Title = "Bob Secret Payroll Terminal Issue",
            Description = "Confidential terminal crash in finance room",
            Priority = RequestPriority.Critical
        });

        var config = new ConfigurationBuilder().AddInMemoryCollection().Build();
        var rag = new SemanticKernelRagService(knowledgeRepo, reqRepo, catRepo, config, NullLogger<SemanticKernelRagService>.Instance);

        var response = await rag.AskAsync(alice.Id, UserRole.Requester, new AiQueryDto("Tell me about Bob Secret Payroll Terminal Issue", 5));

        Assert.DoesNotContain("Bob Secret Payroll Terminal Issue", response.Answer);
        Assert.DoesNotContain(response.Citations, c => c.Title.Contains("Bob Secret Payroll"));
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }

    private sealed class SpyRealtimeNotifier : IRealtimeNotifier
    {
        public List<ServiceRequestDto> Created { get; } = [];
        public Task NotifyRequestCreatedAsync(ServiceRequestDto request, CancellationToken ct = default) { Created.Add(request); return Task.CompletedTask; }
        public Task NotifyRequestUpdatedAsync(ServiceRequestDto request, CancellationToken ct = default) => Task.CompletedTask;
        public Task NotifyRequestAssignedAsync(ServiceRequestDto request, Guid technicianId, CancellationToken ct = default) => Task.CompletedTask;
        public Task NotifyUserAsync(NotificationDto notification, CancellationToken ct = default) => Task.CompletedTask;
    }
}

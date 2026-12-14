using FixFlow.Application.Interfaces;
using FixFlow.Application.Services;
using FixFlow.Infrastructure.AI;
using FixFlow.Infrastructure.Background;
using FixFlow.Infrastructure.Caching;
using FixFlow.Infrastructure.Persistence;
using FixFlow.Infrastructure.Persistence.Repositories;
using FixFlow.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FixFlow.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddFixFlowInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection");
        var provider = configuration["Database:Provider"];

        services.AddDbContext<FixFlowDbContext>(options =>
        {
            if (string.Equals(provider, "Sqlite", StringComparison.OrdinalIgnoreCase) ||
                (!string.IsNullOrWhiteSpace(connectionString) &&
                 connectionString.Contains("Data Source=", StringComparison.OrdinalIgnoreCase) &&
                 !connectionString.Contains("Host=", StringComparison.OrdinalIgnoreCase)))
            {
                options.UseSqlite(string.IsNullOrWhiteSpace(connectionString)
                    ? "Data Source=fixflow_dev.db"
                    : connectionString);
            }
            else
            {
                options.UseNpgsql(connectionString, npgsql =>
                {
                    npgsql.EnableRetryOnFailure(3, TimeSpan.FromSeconds(5), null);
                });
            }
        });

        var jwtSection = configuration.GetSection(JwtSettings.SectionName);
        var jwtSettings = new JwtSettings
        {
            Issuer = jwtSection["Issuer"] ?? "FixFlow.API",
            Audience = jwtSection["Audience"] ?? "FixFlow.Clients",
            SecretKey = jwtSection["SecretKey"] ?? "FixFlow-Super-Secure-Development-JWT-Key-Change-In-Prod-2026!",
            ExpiryMinutes = int.TryParse(jwtSection["ExpiryMinutes"], out var mins) ? mins : 480
        };
        services.AddSingleton(Microsoft.Extensions.Options.Options.Create(jwtSettings));

        services.AddMemoryCache();
        services.AddSingleton<ICacheService, MemoryCacheService>();

        services.AddSingleton<IPasswordHasher, BcryptPasswordHasher>();
        services.AddSingleton<IJwtTokenGenerator, JwtTokenGenerator>();

        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<ICategoryRepository, CategoryRepository>();
        services.AddScoped<IServiceRequestRepository, ServiceRequestRepository>();
        services.AddScoped<INotificationRepository, NotificationRepository>();
        services.AddScoped<IKnowledgeRepository, KnowledgeRepository>();

        services.AddScoped<AuthService>();
        services.AddScoped<CategoryService>();
        services.AddScoped<UserService>();
        services.AddScoped<ServiceRequestService>();
        services.AddScoped<DashboardService>();
        services.AddScoped<NotificationService>();

        services.AddScoped<IRagAiService, SemanticKernelRagService>();

        services.AddSingleton<IBackgroundTaskQueue>(_ => new ChannelBackgroundTaskQueue());
        services.AddHostedService<NotificationQueueBackgroundService>();

        return services;
    }
}

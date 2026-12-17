using System.Text;
using System.Text.Json.Serialization;
using FixFlow.API.Hubs;
using FixFlow.API.Middleware;
using FixFlow.Application.Interfaces;
using FixFlow.Infrastructure;
using FixFlow.Infrastructure.Persistence;
using FixFlow.Infrastructure.Security;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddFixFlowInfrastructure(builder.Configuration);
builder.Services.AddSingleton<IRealtimeNotifier, SignalRRealtimeNotifier>();

builder.Services.AddControllers()
    .AddJsonOptions(opts =>
    {
        opts.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    });

builder.Services.AddSignalR()
    .AddJsonProtocol(opts =>
    {
        opts.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    });

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "FixFlow API",
        Version = "v1",
        Description = "Intelligent Service Request & Resolution Management Platform API"
    });
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Paste your JWT token from POST /api/auth/login"
    });
    c.AddSecurityRequirement(document => new OpenApiSecurityRequirement
    {
        [new OpenApiSecuritySchemeReference("Bearer", document)] = []
    });
});

var jwtSettings = new JwtSettings();
builder.Configuration.GetSection(JwtSettings.SectionName).Bind(jwtSettings);
var keyBytes = Encoding.UTF8.GetBytes(jwtSettings.SecretKey);

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        ValidIssuer = jwtSettings.Issuer,
        ValidAudience = jwtSettings.Audience,
        IssuerSigningKey = new SymmetricSecurityKey(keyBytes)
    };

    options.Events = new JwtBearerEvents
    {
        OnMessageReceived = context =>
        {
            var accessToken = context.Request.Query["access_token"];
            var path = context.HttpContext.Request.Path;
            if (!string.IsNullOrEmpty(accessToken) && path.StartsWithSegments("/hubs/fixflow"))
            {
                context.Token = accessToken;
            }
            return Task.CompletedTask;
        },
        OnChallenge = async context =>
        {
            context.HandleResponse();
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            context.Response.ContentType = "application/problem+json";
            await context.Response.WriteAsJsonAsync(new
            {
                title = "Unauthorized",
                status = 401,
                detail = "Authentication required. Sign in via POST /api/auth/login and pass 'Authorization: Bearer <token>'."
            });
        }
    };
});

builder.Services.AddAuthorization();

builder.Services.AddCors(options =>
{
    options.AddPolicy("FixFlowCors", policy =>
    {
        policy
            .AllowAnyHeader()
            .AllowAnyMethod()
            .SetIsOriginAllowed(_ => true)
            .AllowCredentials();
    });
});

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<FixFlowDbContext>();
    var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
    var ai = scope.ServiceProvider.GetRequiredService<IRagAiService>();
    var useMigrations = app.Configuration.GetValue<bool>("Database:UseMigrations");
    await DbInitializer.InitializeAsync(db, hasher, ai, useMigrations);
}

app.UseMiddleware<GlobalExceptionMiddleware>();

app.UseSwagger();
app.UseSwaggerUI(c => c.SwaggerEndpoint("/swagger/v1/swagger.json", "FixFlow API v1"));

app.UseCors("FixFlowCors");
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHub<FixFlowHub>("/hubs/fixflow");

app.MapGet("/", () => Results.Ok(new
{
    service = "FixFlow API",
    status = "Running",
    swagger = "/swagger",
    health = "/health",
    metrics = "/metrics",
    signalRHub = "/hubs/fixflow"
})).AllowAnonymous();

app.MapGet("/health", async (FixFlowDbContext db) =>
{
    var canConnect = await db.Database.CanConnectAsync();
    return canConnect
        ? Results.Ok(new { status = "Healthy", timestampUtc = DateTime.UtcNow })
        : Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
}).AllowAnonymous();

app.MapGet("/metrics", async (FixFlowDbContext db) =>
{
    var totalRequests = await db.Requests.CountAsync();
    var totalUsers = await db.Users.CountAsync();
    var pendingJobs = await db.NotificationQueueItems.CountAsync();
    var text = $"""
        # HELP fixflow_up Whether the FixFlow API is running
        # TYPE fixflow_up gauge
        fixflow_up 1
        # HELP fixflow_requests_total Total service requests in database
        # TYPE fixflow_requests_total gauge
        fixflow_requests_total {totalRequests}
        # HELP fixflow_users_total Total registered users
        # TYPE fixflow_users_total gauge
        fixflow_users_total {totalUsers}
        # HELP fixflow_queue_items_total Total background queue audit records
        # TYPE fixflow_queue_items_total gauge
        fixflow_queue_items_total {pendingJobs}
        """;
    return Results.Text(text, "text/plain; version=0.0.4");
}).AllowAnonymous();

app.Run();

public partial class Program { }

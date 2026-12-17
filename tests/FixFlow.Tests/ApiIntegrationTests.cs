using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using FixFlow.Application.DTOs;
using FixFlow.Domain.Enums;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace FixFlow.Tests;

public sealed class FixFlowWebFactory : WebApplicationFactory<Program>, IDisposable
{
    private readonly string _dbFile = Path.Combine(Path.GetTempPath(), $"fixflow_test_{Guid.NewGuid():N}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Database:Provider"] = "Sqlite",
                ["Database:UseMigrations"] = "false",
                ["ConnectionStrings:DefaultConnection"] = $"Data Source={_dbFile}"
            });
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (File.Exists(_dbFile))
        {
            try { File.Delete(_dbFile); } catch { }
        }
    }
}

public sealed class ApiIntegrationTests : IClassFixture<FixFlowWebFactory>
{
    private readonly HttpClient _client;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    public ApiIntegrationTests(FixFlowWebFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Health_And_Metrics_And_Categories_Return_Ok()
    {
        var health = await _client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);

        var metrics = await _client.GetStringAsync("/metrics");
        Assert.Contains("fixflow_up 1", metrics);

        var cats = await _client.GetFromJsonAsync<List<CategoryDto>>("/api/categories", JsonOptions);
        Assert.NotNull(cats);
        Assert.True(cats!.Count >= 6);
    }

    [Fact]
    public async Task Protected_Endpoint_Requires_Jwt()
    {
        var res = await _client.GetAsync("/api/requests");
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
        var body = await res.Content.ReadAsStringAsync();
        Assert.Contains("Authentication required", body);
    }

    [Fact]
    public async Task EndToEnd_Request_Lifecycle_And_Rag_Ai_Works()
    {
        // 1. Register a new requester
        var regEmail = $"user_{Guid.NewGuid():N}@fixflow.edu.pk";
        var regRes = await _client.PostAsJsonAsync("/api/auth/register",
            new RegisterRequestDto("Integration Tester", regEmail, "StrongPass@123"), JsonOptions);
        Assert.Equal(HttpStatusCode.Created, regRes.StatusCode);
        var requesterAuth = await regRes.Content.ReadFromJsonAsync<AuthResponseDto>(JsonOptions);
        Assert.NotNull(requesterAuth);

        var categories = await _client.GetFromJsonAsync<List<CategoryDto>>("/api/categories", JsonOptions);
        var itCatId = categories!.First(c => c.Name == "IT Support").Id;

        // 2. Requester submits a service request
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", requesterAuth!.Token);
        var createRes = await _client.PostAsJsonAsync("/api/requests", new CreateServiceRequestDto(
            "Lab A1 Switch Offline",
            "Network switch in Lab A1 has no uplink light since morning.",
            itCatId,
            RequestPriority.Critical), JsonOptions);
        Assert.Equal(HttpStatusCode.Created, createRes.StatusCode);
        var createdReq = await createRes.Content.ReadFromJsonAsync<ServiceRequestDto>(JsonOptions);
        Assert.Equal(RequestStatus.Pending, createdReq!.Status);

        // 3. Requester cannot assign technician (RBAC 403)
        var forbiddenAssign = await _client.PutAsJsonAsync($"/api/admin/requests/{createdReq.Id}/assign",
            new AssignTechnicianDto(requesterAuth.User.Id), JsonOptions);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenAssign.StatusCode);

        // 4. Admin logs in and assigns IT Technician
        var adminLogin = await _client.PostAsJsonAsync("/api/auth/login",
            new LoginRequestDto("admin@fixflow.edu.pk", "Admin@123"), JsonOptions);
        var adminAuth = await adminLogin.Content.ReadFromJsonAsync<AuthResponseDto>(JsonOptions);

        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminAuth!.Token);
        var techs = await _client.GetFromJsonAsync<List<UserDto>>("/api/users/technicians", JsonOptions);
        var techId = techs!.First(t => t.Email == "tech.it@fixflow.edu.pk").Id;

        var assignRes = await _client.PutAsJsonAsync($"/api/admin/requests/{createdReq.Id}/assign",
            new AssignTechnicianDto(techId, "Urgent switch check"), JsonOptions);
        Assert.Equal(HttpStatusCode.OK, assignRes.StatusCode);
        var assignedReq = await assignRes.Content.ReadFromJsonAsync<ServiceRequestDto>(JsonOptions);
        Assert.Equal(RequestStatus.Assigned, assignedReq!.Status);

        // 5. Technician logs in, starts work, and resolves
        var techLogin = await _client.PostAsJsonAsync("/api/auth/login",
            new LoginRequestDto("tech.it@fixflow.edu.pk", "Tech@123"), JsonOptions);
        var techAuth = await techLogin.Content.ReadFromJsonAsync<AuthResponseDto>(JsonOptions);
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", techAuth!.Token);

        var inProgRes = await _client.PutAsJsonAsync($"/api/staff/requests/{createdReq.Id}/status",
            new UpdateRequestStatusDto(RequestStatus.InProgress, "Inspecting uplink fiber"), JsonOptions);
        Assert.Equal(HttpStatusCode.OK, inProgRes.StatusCode);

        var resolveRes = await _client.PutAsJsonAsync($"/api/staff/requests/{createdReq.Id}/status",
            new UpdateRequestStatusDto(RequestStatus.Resolved, "Replaced SFP module", "Replaced faulty SFP transceiver on port 24."), JsonOptions);
        Assert.Equal(HttpStatusCode.OK, resolveRes.StatusCode);

        // 6. Requester verifies resolution and closes request
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", requesterAuth.Token);
        var closeRes = await _client.PostAsJsonAsync($"/api/requests/{createdReq.Id}/updates",
            new AddRequestUpdateDto("Confirmed internet is back!", RequestStatus.Closed), JsonOptions);
        Assert.Equal(HttpStatusCode.Created, closeRes.StatusCode);

        var detail = await _client.GetFromJsonAsync<ServiceRequestDetailDto>($"/api/requests/{createdReq.Id}", JsonOptions);
        Assert.Equal(RequestStatus.Closed, detail!.Request.Status);
        Assert.True(detail.Updates.Count >= 4);

        // 7. Ask Semantic Kernel RAG AI Assistant
        var aiRes = await _client.PostAsJsonAsync("/api/ai/ask",
            new AiQueryDto("What is the procedure for resolving an IT support request?", 3), JsonOptions);
        Assert.Equal(HttpStatusCode.OK, aiRes.StatusCode);
        var aiBody = await aiRes.Content.ReadFromJsonAsync<AiResponseDto>(JsonOptions);
        Assert.NotNull(aiBody);
        Assert.NotEmpty(aiBody!.Citations);
    }
}

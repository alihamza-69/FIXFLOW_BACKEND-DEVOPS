using System.Text.Json;
using System.Text.Json.Serialization;
using FixFlow.Application.DTOs;
using FixFlow.Application.Interfaces;
using Microsoft.Data.Sqlite;

namespace FixFlow.Mobile.Services;

/// <summary>
/// On-device SQLite offline cache and sync queue for .NET MAUI Blazor Hybrid.
/// Allows opening previously synchronized requests and categories without connectivity,
/// and queues new service requests created offline for later synchronization.
/// </summary>
public sealed class SqliteLocalOfflineStore : ILocalOfflineStore
{
    private readonly string _connectionString;
    private bool _initialized;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    public SqliteLocalOfflineStore(string? dbPath = null)
    {
        var path = dbPath ?? Path.Combine(FileSystem.AppDataDirectory, "fixflow_offline.db");
        _connectionString = $"Data Source={path}";
    }

    public async Task InitializeAsync(CancellationToken ct = default)
    {
        if (_initialized) return;

        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);

        const string sql = """
            CREATE TABLE IF NOT EXISTS cached_categories (
                id TEXT PRIMARY KEY,
                payload_json TEXT NOT NULL,
                synced_at_utc TEXT NOT NULL
            );
            CREATE TABLE IF NOT EXISTS cached_requests (
                id TEXT PRIMARY KEY,
                payload_json TEXT NOT NULL,
                synced_at_utc TEXT NOT NULL
            );
            CREATE TABLE IF NOT EXISTS cached_request_details (
                id TEXT PRIMARY KEY,
                payload_json TEXT NOT NULL,
                synced_at_utc TEXT NOT NULL
            );
            CREATE TABLE IF NOT EXISTS pending_offline_requests (
                local_id INTEGER PRIMARY KEY AUTOINCREMENT,
                payload_json TEXT NOT NULL,
                created_at_utc TEXT NOT NULL
            );
            """;

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        await cmd.ExecuteNonQueryAsync(ct);
        _initialized = true;
    }

    public async Task SaveRequestsAsync(IEnumerable<ServiceRequestDto> requests, CancellationToken ct = default)
    {
        await InitializeAsync(ct);
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);

        await using (var clear = conn.CreateCommand())
        {
            clear.Transaction = (SqliteTransaction)tx;
            clear.CommandText = "DELETE FROM cached_requests";
            await clear.ExecuteNonQueryAsync(ct);
        }

        var now = DateTime.UtcNow.ToString("O");
        foreach (var r in requests)
        {
            await using var cmd = conn.CreateCommand();
            cmd.Transaction = (SqliteTransaction)tx;
            cmd.CommandText = "INSERT INTO cached_requests (id, payload_json, synced_at_utc) VALUES ($id, $json, $ts)";
            cmd.Parameters.AddWithValue("$id", r.Id.ToString());
            cmd.Parameters.AddWithValue("$json", JsonSerializer.Serialize(r, JsonOptions));
            cmd.Parameters.AddWithValue("$ts", now);
            await cmd.ExecuteNonQueryAsync(ct);
        }

        await tx.CommitAsync(ct);
    }

    public async Task<IReadOnlyList<ServiceRequestDto>> GetRequestsAsync(CancellationToken ct = default)
    {
        await InitializeAsync(ct);
        var list = new List<ServiceRequestDto>();

        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT payload_json FROM cached_requests";

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            var dto = JsonSerializer.Deserialize<ServiceRequestDto>(reader.GetString(0), JsonOptions);
            if (dto is not null) list.Add(dto);
        }
        return list.OrderByDescending(r => r.CreatedAt).ToList();
    }

    public async Task SaveRequestDetailAsync(ServiceRequestDetailDto detail, CancellationToken ct = default)
    {
        await InitializeAsync(ct);
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO cached_request_details (id, payload_json, synced_at_utc)
            VALUES ($id, $json, $ts)
            ON CONFLICT(id) DO UPDATE SET payload_json = excluded.payload_json, synced_at_utc = excluded.synced_at_utc
            """;
        cmd.Parameters.AddWithValue("$id", detail.Request.Id.ToString());
        cmd.Parameters.AddWithValue("$json", JsonSerializer.Serialize(detail, JsonOptions));
        cmd.Parameters.AddWithValue("$ts", DateTime.UtcNow.ToString("O"));
        await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task<ServiceRequestDetailDto?> GetRequestDetailAsync(Guid requestId, CancellationToken ct = default)
    {
        await InitializeAsync(ct);
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT payload_json FROM cached_request_details WHERE id = $id";
        cmd.Parameters.AddWithValue("$id", requestId.ToString());

        var raw = await cmd.ExecuteScalarAsync(ct) as string;
        return string.IsNullOrWhiteSpace(raw)
            ? null
            : JsonSerializer.Deserialize<ServiceRequestDetailDto>(raw, JsonOptions);
    }

    public async Task SaveCategoriesAsync(IEnumerable<CategoryDto> categories, CancellationToken ct = default)
    {
        await InitializeAsync(ct);
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);

        await using (var clear = conn.CreateCommand())
        {
            clear.Transaction = (SqliteTransaction)tx;
            clear.CommandText = "DELETE FROM cached_categories";
            await clear.ExecuteNonQueryAsync(ct);
        }

        var now = DateTime.UtcNow.ToString("O");
        foreach (var c in categories)
        {
            await using var cmd = conn.CreateCommand();
            cmd.Transaction = (SqliteTransaction)tx;
            cmd.CommandText = "INSERT INTO cached_categories (id, payload_json, synced_at_utc) VALUES ($id, $json, $ts)";
            cmd.Parameters.AddWithValue("$id", c.Id.ToString());
            cmd.Parameters.AddWithValue("$json", JsonSerializer.Serialize(c, JsonOptions));
            cmd.Parameters.AddWithValue("$ts", now);
            await cmd.ExecuteNonQueryAsync(ct);
        }

        await tx.CommitAsync(ct);
    }

    public async Task<IReadOnlyList<CategoryDto>> GetCategoriesAsync(CancellationToken ct = default)
    {
        await InitializeAsync(ct);
        var list = new List<CategoryDto>();

        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT payload_json FROM cached_categories";

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            var dto = JsonSerializer.Deserialize<CategoryDto>(reader.GetString(0), JsonOptions);
            if (dto is not null) list.Add(dto);
        }
        return list.OrderBy(c => c.Name).ToList();
    }

    public async Task EnqueueOfflineRequestAsync(CreateServiceRequestDto pendingRequest, CancellationToken ct = default)
    {
        await InitializeAsync(ct);
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "INSERT INTO pending_offline_requests (payload_json, created_at_utc) VALUES ($json, $ts)";
        cmd.Parameters.AddWithValue("$json", JsonSerializer.Serialize(pendingRequest, JsonOptions));
        cmd.Parameters.AddWithValue("$ts", DateTime.UtcNow.ToString("O"));
        await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task<IReadOnlyList<(long LocalId, CreateServiceRequestDto Payload)>> GetPendingOfflineRequestsAsync(CancellationToken ct = default)
    {
        await InitializeAsync(ct);
        var list = new List<(long, CreateServiceRequestDto)>();

        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT local_id, payload_json FROM pending_offline_requests ORDER BY local_id ASC";

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            var id = reader.GetInt64(0);
            var payload = JsonSerializer.Deserialize<CreateServiceRequestDto>(reader.GetString(1), JsonOptions);
            if (payload is not null) list.Add((id, payload));
        }
        return list;
    }

    public async Task RemovePendingOfflineRequestAsync(long localId, CancellationToken ct = default)
    {
        await InitializeAsync(ct);
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM pending_offline_requests WHERE local_id = $id";
        cmd.Parameters.AddWithValue("$id", localId);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task<DateTime?> GetLastSyncTimeUtcAsync(CancellationToken ct = default)
    {
        await InitializeAsync(ct);
        await using var conn = new SqliteConnection(_connectionString);
        await conn.OpenAsync(ct);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT MAX(synced_at_utc) FROM cached_requests";
        var raw = await cmd.ExecuteScalarAsync(ct) as string;
        return DateTime.TryParse(raw, out var dt) ? dt.ToUniversalTime() : null;
    }
}

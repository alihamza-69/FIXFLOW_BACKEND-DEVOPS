using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace FixFlow.Infrastructure.Persistence;

/// <summary>
/// Design-time factory for generating PostgreSQL (Npgsql) EF Core migrations for Supabase.
/// </summary>
public sealed class FixFlowDbContextFactory : IDesignTimeDbContextFactory<FixFlowDbContext>
{
    public FixFlowDbContext CreateDbContext(string[] args)
    {
        var conn = Environment.GetEnvironmentVariable("FIXFLOW_MIGRATION_CONN")
                   ?? "Host=localhost;Port=5432;Database=fixflow;Username=postgres;Password=postgres";

        var optionsBuilder = new DbContextOptionsBuilder<FixFlowDbContext>();
        optionsBuilder.UseNpgsql(conn);
        return new FixFlowDbContext(optionsBuilder.Options);
    }
}

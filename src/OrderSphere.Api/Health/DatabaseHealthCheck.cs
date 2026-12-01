using Microsoft.Extensions.Diagnostics.HealthChecks;
using OrderSphere.Infrastructure.Data;

namespace OrderSphere.Api.Health;

/// <summary>
/// Custom ASP.NET Core Health Check that verifies the SQLite database is actually reachable.
/// Without this, /health only reports that Kestrel is running even if the DB is unavailable.
/// </summary>
public sealed class DatabaseHealthCheck : IHealthCheck
{
    private readonly ApplicationDbContext _dbContext;

    public DatabaseHealthCheck(ApplicationDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var canConnect = await _dbContext.Database.CanConnectAsync(cancellationToken);

            return canConnect
                ? HealthCheckResult.Healthy("SQLite database is reachable.")
                : HealthCheckResult.Unhealthy("Cannot connect to the SQLite database.");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("Database health check threw an exception.", ex);
        }
    }
}

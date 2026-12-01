using Infra.Persistence;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Infra.HealthChecks;

// Health check that MySQL is reachable.
internal sealed class MySqlHealthCheck : IHealthCheck
{
    private readonly CheckoutDbContext _dbContext;

    public MySqlHealthCheck(CheckoutDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    // Reports whether the database can connect.
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        return await _dbContext.Database.CanConnectAsync(cancellationToken)
            ? HealthCheckResult.Healthy()
            : new HealthCheckResult(context.Registration.FailureStatus, "Cannot connect to MySQL.");
    }
}

using Infra.Persistence;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Infra.HealthChecks;

internal sealed class MySqlHealthCheck(CheckoutDbContext db) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        return await db.Database.CanConnectAsync(cancellationToken)
            ? HealthCheckResult.Healthy()
            : new HealthCheckResult(context.Registration.FailureStatus, "Cannot connect to MySQL.");
    }
}

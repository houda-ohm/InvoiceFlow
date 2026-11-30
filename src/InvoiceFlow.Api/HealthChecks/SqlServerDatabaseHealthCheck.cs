using InvoiceFlow.Infrastructure.Data;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace InvoiceFlow.Api.HealthChecks;

public sealed class SqlServerDatabaseHealthCheck(InvoiceDbContext context) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext healthCheckContext,
        CancellationToken cancellationToken = default)
    {
        var canConnect = await context.Database.CanConnectAsync(cancellationToken);

        return canConnect
            ? HealthCheckResult.Healthy()
            : HealthCheckResult.Unhealthy();
    }
}

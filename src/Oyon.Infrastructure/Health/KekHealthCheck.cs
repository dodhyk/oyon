using System.Security.Cryptography;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Oyon.Application.Security;
using Oyon.Infrastructure.Security;

namespace Oyon.Infrastructure.Health;

public sealed class KekHealthCheck(IKeyManagementProvider keyManagementProvider) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (keyManagementProvider is LocalKeyManagementProvider localProvider)
            {
                var kek = await localProvider.LoadKekAsync(cancellationToken);
                CryptographicOperations.ZeroMemory(kek);
            }

            return HealthCheckResult.Healthy("Key management provider is ready.");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("Key management provider is not ready.", ex);
        }
    }
}

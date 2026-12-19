using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Oyon.Application.Connections;
using Oyon.Application.Security;
using Oyon.Infrastructure.Connections;
using Oyon.Infrastructure.Health;
using Oyon.Infrastructure.Persistence;
using Oyon.Infrastructure.Security;

namespace Oyon.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddOyonInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.Configure<KeyManagementOptions>(options =>
        {
            options.KekPath = configuration["OYON_KEK_PATH"]
                ?? configuration["KeyManagement:KekPath"]
                ?? "/run/secrets/oyon-kek.key";
            options.KeyVersion = configuration["OYON_KEK_VERSION"]
                ?? configuration["KeyManagement:KeyVersion"]
                ?? "v1";
        });

        services.AddSingleton<IKeyManagementProvider, LocalKeyManagementProvider>();
        services.AddSingleton<ICredentialEncryptionService, AesGcmCredentialEncryptionService>();
        services.AddScoped<DatabaseConnectionService>();
        services.AddScoped<IDatabaseQueryExecutor, PostgresQueryExecutor>();

        var connectionString = configuration.GetConnectionString("DefaultConnection");
        if (!string.IsNullOrWhiteSpace(connectionString))
        {
            services.AddSingleton(_ => NpgsqlDataSource.Create(connectionString));
            services.AddScoped<IDatabaseConnectionRepository, PostgresConnectionRepository>();
            services.AddHostedService<PostgresDatabaseInitializer>();
            services.AddHealthChecks()
                .AddCheck<PostgresHealthCheck>("postgres")
                .AddCheck<KekHealthCheck>("kek");
        }
        else
        {
            services.AddHealthChecks()
                .AddCheck<KekHealthCheck>("kek");
        }

        return services;
    }
}

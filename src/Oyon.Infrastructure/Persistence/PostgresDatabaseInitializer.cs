using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace Oyon.Infrastructure.Persistence;

/// <summary>
/// Ensures the internal PostgreSQL schema exists on startup.
/// Plaintext passwords are never part of the database schema.
/// </summary>
public sealed class PostgresDatabaseInitializer(
    NpgsqlDataSource dataSource,
    ILogger<PostgresDatabaseInitializer> logger) : IHostedService
{
    private const string SchemaSql = """
        CREATE TABLE IF NOT EXISTS database_connections (
            id UUID PRIMARY KEY,
            name TEXT NOT NULL,
            provider_type TEXT NOT NULL,
            host TEXT NOT NULL,
            port INTEGER NOT NULL,
            database_name TEXT NOT NULL,
            username TEXT NOT NULL,
            credential_ciphertext BYTEA NOT NULL,
            wrapped_dek BYTEA NOT NULL,
            encryption_nonce BYTEA NOT NULL,
            encryption_auth_tag BYTEA NOT NULL,
            key_version TEXT NOT NULL,
            encryption_algorithm TEXT NOT NULL,
            created_at_utc TIMESTAMPTZ NOT NULL,
            updated_at_utc TIMESTAMPTZ NOT NULL
        );
        """;

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var cmd = dataSource.CreateCommand(SchemaSql);
            await cmd.ExecuteNonQueryAsync(cancellationToken);
            logger.LogInformation("PostgreSQL schema verified.");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to initialize PostgreSQL schema.");
            throw;
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}

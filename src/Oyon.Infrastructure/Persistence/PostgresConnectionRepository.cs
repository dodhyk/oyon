using Npgsql;
using Oyon.Application.Connections;
using Oyon.Domain.Entities;
using Oyon.Domain.Security;

namespace Oyon.Infrastructure.Persistence;

public sealed class PostgresConnectionRepository(NpgsqlDataSource dataSource) : IDatabaseConnectionRepository
{
    public async Task CreateAsync(DatabaseConnection connection, CancellationToken cancellationToken = default)
    {
        const string sql = """
            INSERT INTO database_connections (
                id, name, provider_type, host, port, database_name, username,
                credential_ciphertext, wrapped_dek, encryption_nonce, encryption_auth_tag,
                key_version, encryption_algorithm, created_at_utc, updated_at_utc
            ) VALUES (
                @id, @name, @provider_type, @host, @port, @database_name, @username,
                @credential_ciphertext, @wrapped_dek, @encryption_nonce, @encryption_auth_tag,
                @key_version, @encryption_algorithm, @created_at_utc, @updated_at_utc
            );
            """;

        await using var cmd = dataSource.CreateCommand(sql);
        cmd.Parameters.AddWithValue("id", connection.Id);
        cmd.Parameters.AddWithValue("name", connection.Name);
        cmd.Parameters.AddWithValue("provider_type", connection.ProviderType);
        cmd.Parameters.AddWithValue("host", connection.Host);
        cmd.Parameters.AddWithValue("port", connection.Port);
        cmd.Parameters.AddWithValue("database_name", connection.DatabaseName);
        cmd.Parameters.AddWithValue("username", connection.Username);
        cmd.Parameters.AddWithValue("credential_ciphertext", connection.EncryptedPassword.Ciphertext);
        cmd.Parameters.AddWithValue("wrapped_dek", connection.EncryptedPassword.WrappedDek);
        cmd.Parameters.AddWithValue("encryption_nonce", connection.EncryptedPassword.Nonce);
        cmd.Parameters.AddWithValue("encryption_auth_tag", connection.EncryptedPassword.AuthTag);
        cmd.Parameters.AddWithValue("key_version", connection.EncryptedPassword.KeyVersion);
        cmd.Parameters.AddWithValue("encryption_algorithm", connection.EncryptedPassword.Algorithm);
        cmd.Parameters.AddWithValue("created_at_utc", connection.CreatedAtUtc);
        cmd.Parameters.AddWithValue("updated_at_utc", connection.UpdatedAtUtc);

        await cmd.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<DatabaseConnection?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT id, name, provider_type, host, port, database_name, username,
                   credential_ciphertext, wrapped_dek, encryption_nonce, encryption_auth_tag,
                   key_version, encryption_algorithm, created_at_utc, updated_at_utc
            FROM database_connections
            WHERE id = @id;
            """;

        await using var cmd = dataSource.CreateCommand(sql);
        cmd.Parameters.AddWithValue("id", id);

        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? MapRow(reader) : null;
    }

    public async Task<IReadOnlyList<DatabaseConnection>> ListAsync(CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT id, name, provider_type, host, port, database_name, username,
                   credential_ciphertext, wrapped_dek, encryption_nonce, encryption_auth_tag,
                   key_version, encryption_algorithm, created_at_utc, updated_at_utc
            FROM database_connections
            ORDER BY created_at_utc DESC;
            """;

        await using var cmd = dataSource.CreateCommand(sql);
        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);

        var results = new List<DatabaseConnection>();
        while (await reader.ReadAsync(cancellationToken))
        {
            results.Add(MapRow(reader));
        }

        return results;
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        const string sql = "DELETE FROM database_connections WHERE id = @id;";
        await using var cmd = dataSource.CreateCommand(sql);
        cmd.Parameters.AddWithValue("id", id);
        var affected = await cmd.ExecuteNonQueryAsync(cancellationToken);
        return affected > 0;
    }

    private static DatabaseConnection MapRow(NpgsqlDataReader reader) =>
        new()
        {
            Id = reader.GetGuid(0),
            Name = reader.GetString(1),
            ProviderType = reader.GetString(2),
            Host = reader.GetString(3),
            Port = reader.GetInt32(4),
            DatabaseName = reader.GetString(5),
            Username = reader.GetString(6),
            EncryptedPassword = new EncryptedCredential(
                Ciphertext: (byte[])reader[7],
                WrappedDek: (byte[])reader[8],
                Nonce: (byte[])reader[9],
                AuthTag: (byte[])reader[10],
                KeyVersion: reader.GetString(11),
                Algorithm: reader.GetString(12)),
            CreatedAtUtc = reader.GetFieldValue<DateTimeOffset>(13),
            UpdatedAtUtc = reader.GetFieldValue<DateTimeOffset>(14)
        };
}

using System.Globalization;
using Npgsql;
using Oyon.Application.Connections;
using Oyon.Application.Security;

namespace Oyon.Infrastructure.Connections;

public sealed class PostgresQueryExecutor(
    IDatabaseConnectionRepository repository,
    ICredentialEncryptionService encryptionService) : IDatabaseQueryExecutor
{
    private const int MaxRows = 5000;

    public async Task<QueryResultDataset> ExecuteReadOnlyQueryAsync(
        Guid connectionId,
        string sqlQuery,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sqlQuery);

        var connection = await repository.GetByIdAsync(connectionId, cancellationToken)
            ?? throw new KeyNotFoundException($"Connection {connectionId} was not found.");

        if (!connection.ProviderType.Equals("PostgreSQL", StringComparison.OrdinalIgnoreCase))
        {
            throw new NotSupportedException($"Direct query execution is currently supported for PostgreSQL only (got {connection.ProviderType}).");
        }

        var password = await encryptionService.DecryptAsync(connection.EncryptedPassword, cancellationToken);

        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = connection.Host,
            Port = connection.Port,
            Database = connection.DatabaseName,
            Username = connection.Username,
            Password = password,
            Timeout = 10,
            CommandTimeout = 15
        };

        await using var conn = new NpgsqlConnection(builder.ConnectionString);
        await conn.OpenAsync(cancellationToken);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = sqlQuery;

        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        var columns = Enumerable.Range(0, reader.FieldCount)
            .Select(reader.GetName)
            .ToList();

        var rows = new List<Dictionary<string, string>>();
        while (rows.Count < MaxRows && await reader.ReadAsync(cancellationToken))
        {
            var row = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < columns.Count; i++)
            {
                var val = reader.IsDBNull(i)
                    ? ""
                    : Convert.ToString(reader.GetValue(i), CultureInfo.InvariantCulture) ?? "";
                row[columns[i]] = val;
            }
            rows.Add(row);
        }

        return new QueryResultDataset(columns, rows);
    }
}

namespace Oyon.Application.Connections;

public sealed record QueryResultDataset(
    IReadOnlyList<string> Columns,
    IReadOnlyList<Dictionary<string, string>> Rows);

public interface IDatabaseQueryExecutor
{
    Task<QueryResultDataset> ExecuteReadOnlyQueryAsync(
        Guid connectionId,
        string sqlQuery,
        CancellationToken cancellationToken = default);
}

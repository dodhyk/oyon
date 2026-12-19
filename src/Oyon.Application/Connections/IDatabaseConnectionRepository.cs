using Oyon.Domain.Entities;

namespace Oyon.Application.Connections;

public interface IDatabaseConnectionRepository
{
    Task CreateAsync(DatabaseConnection connection, CancellationToken cancellationToken = default);
    Task<DatabaseConnection?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<DatabaseConnection>> ListAsync(CancellationToken cancellationToken = default);
    Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}

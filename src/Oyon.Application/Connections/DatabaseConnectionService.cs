using Oyon.Application.Security;
using Oyon.Domain.Entities;

namespace Oyon.Application.Connections;

public sealed record CreateConnectionRequest(
    string Name,
    string ProviderType,
    string Host,
    int Port,
    string DatabaseName,
    string Username,
    string Password)
{
    public override string ToString() =>
        $"CreateConnectionRequest {{ Name = {Name}, ProviderType = {ProviderType}, Host = {Host}, Port = {Port}, DatabaseName = {DatabaseName}, Username = {Username}, Password = [REDACTED] }}";
}

public sealed record ConnectionSummaryDto(
    Guid Id,
    string Name,
    string ProviderType,
    string Host,
    int Port,
    string DatabaseName,
    string Username,
    string KeyVersion,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc);

public sealed class DatabaseConnectionService(
    IDatabaseConnectionRepository repository,
    ICredentialEncryptionService encryptionService)
{
    public async Task<ConnectionSummaryDto> CreateConnectionAsync(
        CreateConnectionRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(request.Name);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.ProviderType);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.Host);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.DatabaseName);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.Username);
        ArgumentException.ThrowIfNullOrEmpty(request.Password);

        if (request.Port is <= 0 or > 65535)
        {
            throw new ArgumentOutOfRangeException(nameof(request.Port), "Port must be between 1 and 65535.");
        }

        var encryptedPassword = await encryptionService.EncryptAsync(request.Password, cancellationToken);
        var now = DateTimeOffset.UtcNow;

        var entity = new DatabaseConnection
        {
            Id = Guid.NewGuid(),
            Name = request.Name.Trim(),
            ProviderType = request.ProviderType.Trim(),
            Host = request.Host.Trim(),
            Port = request.Port,
            DatabaseName = request.DatabaseName.Trim(),
            Username = request.Username.Trim(),
            EncryptedPassword = encryptedPassword,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        await repository.CreateAsync(entity, cancellationToken);
        return ToSummary(entity);
    }

    public async Task<IReadOnlyList<ConnectionSummaryDto>> ListConnectionsAsync(
        CancellationToken cancellationToken = default)
    {
        var items = await repository.ListAsync(cancellationToken);
        return items.Select(ToSummary).ToList();
    }

    public async Task<ConnectionSummaryDto?> GetConnectionAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var item = await repository.GetByIdAsync(id, cancellationToken);
        return item is null ? null : ToSummary(item);
    }

    public Task<bool> DeleteConnectionAsync(
        Guid id,
        CancellationToken cancellationToken = default) =>
        repository.DeleteAsync(id, cancellationToken);

    private static ConnectionSummaryDto ToSummary(DatabaseConnection entity) =>
        new(
            entity.Id,
            entity.Name,
            entity.ProviderType,
            entity.Host,
            entity.Port,
            entity.DatabaseName,
            entity.Username,
            entity.EncryptedPassword.KeyVersion,
            entity.CreatedAtUtc,
            entity.UpdatedAtUtc);
}

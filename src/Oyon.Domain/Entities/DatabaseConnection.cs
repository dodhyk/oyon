using Oyon.Domain.Security;

namespace Oyon.Domain.Entities;

/// <summary>
/// Represents an external database connection configured in Oyon.
/// Credentials are stored exclusively in envelope-encrypted form.
/// </summary>
public sealed class DatabaseConnection
{
    public Guid Id { get; init; }
    public required string Name { get; init; }
    public required string ProviderType { get; init; }
    public required string Host { get; init; }
    public required int Port { get; init; }
    public required string DatabaseName { get; init; }
    public required string Username { get; init; }
    public required EncryptedCredential EncryptedPassword { get; init; }
    public DateTimeOffset CreatedAtUtc { get; init; }
    public DateTimeOffset UpdatedAtUtc { get; init; }
}

namespace Oyon.Application.Security;

/// <summary>
/// Abstraction for wrapping and unwrapping Data Encryption Keys (DEKs)
/// using a Key Encryption Key (KEK).
/// Implementations may use a local KEK (MVP), Google Cloud KMS, HashiCorp Vault, or OpenBao.
/// </summary>
public interface IKeyManagementProvider
{
    Task<byte[]> WrapKeyAsync(
        byte[] dataEncryptionKey,
        CancellationToken cancellationToken = default);

    Task<byte[]> UnwrapKeyAsync(
        byte[] wrappedDataEncryptionKey,
        CancellationToken cancellationToken = default);
}

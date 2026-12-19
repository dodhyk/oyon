using Oyon.Domain.Security;

namespace Oyon.Application.Security;

/// <summary>
/// Abstraction for encrypting and decrypting sensitive credentials
/// using envelope encryption (AES-256-GCM + DEK/KEK).
/// </summary>
public interface ICredentialEncryptionService
{
    Task<EncryptedCredential> EncryptAsync(
        string plaintext,
        CancellationToken cancellationToken = default);

    Task<string> DecryptAsync(
        EncryptedCredential encryptedCredential,
        CancellationToken cancellationToken = default);
}

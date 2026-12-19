using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using Oyon.Application.Security;
using Oyon.Domain.Security;

namespace Oyon.Infrastructure.Security;

/// <summary>
/// Envelope encryption service using AES-256-GCM with a unique DEK and unique 96-bit nonce
/// for every credential encryption operation.
/// </summary>
public sealed class AesGcmCredentialEncryptionService(
    IKeyManagementProvider keyManagementProvider,
    IOptions<KeyManagementOptions> options) : ICredentialEncryptionService
{
    private const int DekSizeBytes = 32; // 256 bits
    private const int NonceSizeBytes = 12; // 96 bits
    private const int TagSizeBytes = 16; // 128 bits

    private readonly KeyManagementOptions _options = options.Value;

    public async Task<EncryptedCredential> EncryptAsync(
        string plaintext,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(plaintext);

        var dek = new byte[DekSizeBytes];
        RandomNumberGenerator.Fill(dek);

        var plaintextBytes = Encoding.UTF8.GetBytes(plaintext);
        try
        {
            var nonce = new byte[NonceSizeBytes];
            RandomNumberGenerator.Fill(nonce);

            var ciphertext = new byte[plaintextBytes.Length];
            var authTag = new byte[TagSizeBytes];

            using (var aes = new AesGcm(dek, TagSizeBytes))
            {
                aes.Encrypt(nonce, plaintextBytes, ciphertext, authTag);
            }

            var wrappedDek = await keyManagementProvider.WrapKeyAsync(dek, cancellationToken);

            return new EncryptedCredential(
                Ciphertext: ciphertext,
                WrappedDek: wrappedDek,
                Nonce: nonce,
                AuthTag: authTag,
                KeyVersion: _options.KeyVersion,
                Algorithm: "AES-256-GCM");
        }
        finally
        {
            CryptographicOperations.ZeroMemory(dek);
            CryptographicOperations.ZeroMemory(plaintextBytes);
        }
    }

    public async Task<string> DecryptAsync(
        EncryptedCredential encryptedCredential,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(encryptedCredential);

        if (encryptedCredential.Nonce.Length != NonceSizeBytes)
        {
            throw new CryptographicException("Invalid credential nonce length.");
        }

        if (encryptedCredential.AuthTag.Length != TagSizeBytes)
        {
            throw new CryptographicException("Invalid credential authentication tag length.");
        }

        var dek = await keyManagementProvider.UnwrapKeyAsync(encryptedCredential.WrappedDek, cancellationToken);
        var plaintextBytes = new byte[encryptedCredential.Ciphertext.Length];

        try
        {
            using (var aes = new AesGcm(dek, TagSizeBytes))
            {
                aes.Decrypt(
                    encryptedCredential.Nonce,
                    encryptedCredential.Ciphertext,
                    encryptedCredential.AuthTag,
                    plaintextBytes);
            }

            return Encoding.UTF8.GetString(plaintextBytes);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(dek);
            CryptographicOperations.ZeroMemory(plaintextBytes);
        }
    }
}

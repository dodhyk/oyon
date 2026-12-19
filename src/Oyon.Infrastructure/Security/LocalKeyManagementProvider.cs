using System.Security.Cryptography;
using Microsoft.Extensions.Options;
using Oyon.Application.Security;

namespace Oyon.Infrastructure.Security;

/// <summary>
/// MVP local Key Management Provider that reads a 256-bit KEK from a mounted secret file
/// and wraps/unwraps per-credential DEKs using AES-256-GCM.
/// </summary>
public sealed class LocalKeyManagementProvider(IOptions<KeyManagementOptions> options) : IKeyManagementProvider
{
    private const int KeySizeBytes = 32; // 256 bits
    private const int NonceSizeBytes = 12; // 96 bits
    private const int TagSizeBytes = 16; // 128 bits

    private readonly KeyManagementOptions _options = options.Value;

    public async Task<byte[]> WrapKeyAsync(
        byte[] dataEncryptionKey,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dataEncryptionKey);
        if (dataEncryptionKey.Length != KeySizeBytes)
        {
            throw new ArgumentException($"DEK must be {KeySizeBytes} bytes.", nameof(dataEncryptionKey));
        }

        var kek = await LoadKekAsync(cancellationToken);
        try
        {
            var nonce = new byte[NonceSizeBytes];
            RandomNumberGenerator.Fill(nonce);

            var ciphertext = new byte[dataEncryptionKey.Length];
            var tag = new byte[TagSizeBytes];

            using var aes = new AesGcm(kek, TagSizeBytes);
            aes.Encrypt(nonce, dataEncryptionKey, ciphertext, tag);

            // Layout: [12-byte nonce][16-byte tag][32-byte ciphertext]
            var wrapped = new byte[NonceSizeBytes + TagSizeBytes + ciphertext.Length];
            Buffer.BlockCopy(nonce, 0, wrapped, 0, NonceSizeBytes);
            Buffer.BlockCopy(tag, 0, wrapped, NonceSizeBytes, TagSizeBytes);
            Buffer.BlockCopy(ciphertext, 0, wrapped, NonceSizeBytes + TagSizeBytes, ciphertext.Length);
            return wrapped;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(kek);
        }
    }

    public async Task<byte[]> UnwrapKeyAsync(
        byte[] wrappedDataEncryptionKey,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(wrappedDataEncryptionKey);
        var minLength = NonceSizeBytes + TagSizeBytes + KeySizeBytes;
        if (wrappedDataEncryptionKey.Length != minLength)
        {
            throw new CryptographicException("Wrapped DEK has an invalid length.");
        }

        var kek = await LoadKekAsync(cancellationToken);
        try
        {
            return UnwrapWithKek(kek, wrappedDataEncryptionKey);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(kek);
        }
    }

    private static byte[] UnwrapWithKek(byte[] kek, byte[] wrappedDataEncryptionKey)
    {
        var nonce = wrappedDataEncryptionKey.AsSpan(0, NonceSizeBytes);
        var tag = wrappedDataEncryptionKey.AsSpan(NonceSizeBytes, TagSizeBytes);
        var ciphertext = wrappedDataEncryptionKey.AsSpan(NonceSizeBytes + TagSizeBytes);

        var dek = new byte[KeySizeBytes];
        using var aes = new AesGcm(kek, TagSizeBytes);
        aes.Decrypt(nonce, ciphertext, tag, dek);
        return dek;
    }

    internal async Task<byte[]> LoadKekAsync(CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_options.KekPath) || !File.Exists(_options.KekPath))
        {
            throw new InvalidOperationException("Local KEK file is not available at the configured path.");
        }

        var rawBytes = await File.ReadAllBytesAsync(_options.KekPath, cancellationToken);
        if (rawBytes.Length == KeySizeBytes)
        {
            return rawBytes;
        }

        var text = System.Text.Encoding.UTF8.GetString(rawBytes).Trim();
        byte[] decoded;
        try
        {
            decoded = Convert.FromBase64String(text);
        }
        catch (FormatException ex)
        {
            throw new InvalidOperationException("Local KEK file is neither 32 raw bytes nor valid Base64.", ex);
        }

        if (decoded.Length != KeySizeBytes)
        {
            CryptographicOperations.ZeroMemory(decoded);
            throw new InvalidOperationException($"Local KEK must decode to {KeySizeBytes} bytes (256 bits).");
        }

        return decoded;
    }
}

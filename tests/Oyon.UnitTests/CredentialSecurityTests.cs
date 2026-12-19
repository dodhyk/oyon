using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using Oyon.Domain.Entities;
using Oyon.Domain.Security;
using Oyon.Infrastructure.Security;

namespace Oyon.UnitTests;

public sealed class CredentialSecurityTests : IDisposable
{
    private readonly string _tempDir;
    private readonly string _kekPath;
    private readonly string _wrongKekPath;

    public CredentialSecurityTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"oyon-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);

        _kekPath = Path.Combine(_tempDir, "oyon-kek.key");
        _wrongKekPath = Path.Combine(_tempDir, "wrong-kek.key");

        var key1 = new byte[32];
        RandomNumberGenerator.Fill(key1);
        File.WriteAllText(_kekPath, Convert.ToBase64String(key1));

        var key2 = new byte[32];
        RandomNumberGenerator.Fill(key2);
        File.WriteAllText(_wrongKekPath, Convert.ToBase64String(key2));
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    private static AesGcmCredentialEncryptionService CreateService(string kekPath, string version = "v1")
    {
        var options = Options.Create(new KeyManagementOptions
        {
            KekPath = kekPath,
            KeyVersion = version
        });
        var kms = new LocalKeyManagementProvider(options);
        return new AesGcmCredentialEncryptionService(kms, options);
    }

    [Fact]
    public async Task EncryptAndDecrypt_RoundTrip_ReturnsOriginalPlaintext()
    {
        var service = CreateService(_kekPath);
        const string secret = "Super$ecretDbPass!2026";

        var encrypted = await service.EncryptAsync(secret);
        var decrypted = await service.DecryptAsync(encrypted);

        Assert.Equal(secret, decrypted);
        Assert.Equal("AES-256-GCM", encrypted.Algorithm);
        Assert.Equal("v1", encrypted.KeyVersion);
    }

    [Fact]
    public async Task Decrypt_WithWrongKek_ThrowsCryptographicException()
    {
        var encryptService = CreateService(_kekPath);
        var wrongDecryptService = CreateService(_wrongKekPath);

        var encrypted = await encryptService.EncryptAsync("my-db-password");

        await Assert.ThrowsAnyAsync<CryptographicException>(() =>
            wrongDecryptService.DecryptAsync(encrypted));
    }

    [Fact]
    public async Task Decrypt_WithTamperedCiphertext_IsRejected()
    {
        var service = CreateService(_kekPath);
        var encrypted = await service.EncryptAsync("my-db-password");

        var tamperedCiphertext = (byte[])encrypted.Ciphertext.Clone();
        tamperedCiphertext[0] ^= 0xFF;

        var tampered = encrypted with { Ciphertext = tamperedCiphertext };

        await Assert.ThrowsAnyAsync<CryptographicException>(() =>
            service.DecryptAsync(tampered));
    }

    [Fact]
    public async Task Decrypt_WithInvalidAuthTag_IsRejected()
    {
        var service = CreateService(_kekPath);
        var encrypted = await service.EncryptAsync("my-db-password");

        var tamperedTag = (byte[])encrypted.AuthTag.Clone();
        tamperedTag[0] ^= 0xFF;

        var tampered = encrypted with { AuthTag = tamperedTag };

        await Assert.ThrowsAnyAsync<CryptographicException>(() =>
            service.DecryptAsync(tampered));
    }

    [Fact]
    public async Task Encrypt_GeneratesUnique12ByteNonces_AndUniqueWrappedDeks()
    {
        var service = CreateService(_kekPath);
        const string secret = "identical-password";

        var first = await service.EncryptAsync(secret);
        var second = await service.EncryptAsync(secret);

        Assert.Equal(12, first.Nonce.Length);
        Assert.Equal(12, second.Nonce.Length);
        Assert.Equal(16, first.AuthTag.Length);
        Assert.NotEqual(first.Nonce, second.Nonce);
        Assert.NotEqual(first.WrappedDek, second.WrappedDek);
        Assert.NotEqual(first.Ciphertext, second.Ciphertext);
    }

    [Fact]
    public async Task EncryptedCredential_DoesNotContainPlaintextBytesOrText()
    {
        var service = CreateService(_kekPath);
        const string secret = "PlaintextShouldNeverAppear";

        var encrypted = await service.EncryptAsync(secret);
        var secretBytes = Encoding.UTF8.GetBytes(secret);

        Assert.DoesNotContain(secret, encrypted.ToString());
        Assert.False(encrypted.Ciphertext.SequenceEqual(secretBytes));

        // Ensure DatabaseConnection domain entity has no plaintext password property
        var hasPlaintextProp = typeof(DatabaseConnection)
            .GetProperties()
            .Any(p => p.Name.Equals("Password", StringComparison.OrdinalIgnoreCase));
        Assert.False(hasPlaintextProp);
    }
}

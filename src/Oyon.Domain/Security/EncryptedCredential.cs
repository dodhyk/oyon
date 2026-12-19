namespace Oyon.Domain.Security;

/// <summary>
/// Represents an AES-256-GCM envelope-encrypted credential.
/// Plaintext secrets are never stored in this type.
/// </summary>
public sealed record EncryptedCredential(
    byte[] Ciphertext,
    byte[] WrappedDek,
    byte[] Nonce,
    byte[] AuthTag,
    string KeyVersion,
    string Algorithm = "AES-256-GCM")
{
    public override string ToString() =>
        $"EncryptedCredential {{ Algorithm = {Algorithm}, KeyVersion = {KeyVersion}, CiphertextBytes = {Ciphertext.Length} }}";
}

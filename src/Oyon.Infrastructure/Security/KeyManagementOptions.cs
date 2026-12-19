namespace Oyon.Infrastructure.Security;

public sealed class KeyManagementOptions
{
    public string KekPath { get; set; } = "/run/secrets/oyon-kek.key";
    public string KeyVersion { get; set; } = "v1";
}

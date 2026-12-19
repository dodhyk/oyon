# Oyon Local KEK Secrets Directory

This directory holds the **Local Key Encryption Key (KEK)** used by the Oyon API to wrap and unwrap per-credential Data Encryption Keys (DEKs).

## Security Rules

- **NEVER** commit `*.key` files or any real secret to Git.
- **NEVER** mount this directory into the `postgres` or `frontend` containers.
- Only the `api` container receives **read-only** access to `secrets/oyon-kek.key` at `/run/secrets/oyon-kek.key`.

## Generate a Local KEK (256-bit / 32 bytes)

### Linux / macOS / Git Bash
```bash
openssl rand -base64 32 > secrets/oyon-kek.key
chmod 600 secrets/oyon-kek.key
```

### PowerShell (Windows)
```powershell
$bytes = New-Object byte[] 32
[System.Security.Cryptography.RandomNumberGenerator]::Fill($bytes)
[System.IO.File]::WriteAllText("secrets/oyon-kek.key", [Convert]::ToBase64String($bytes))
```

> [!WARNING]
> **Backup Warning:** If `secrets/oyon-kek.key` is permanently lost, encrypted database credentials stored in PostgreSQL **cannot be recovered** even if you have a full PostgreSQL backup. Always back up your KEK separately and securely from your database backups.

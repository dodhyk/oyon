# Oyon — Data Change Detection & Difference Checking Platform

> **Guiding Principle:** *Design for Production, Implement for MVP.*

Oyon is a Data Change Detection / Data Difference Checking platform built as a **.NET 8 Modular Monolith** with a **React + TypeScript + Vite** frontend, **PostgreSQL** internal database, and **Docker Compose** containerization.

> [!NOTE]
> **Current Testing Scope:** Active end-to-end testing in the Checker UI is currently focused on **Excel (`.xlsx`/`.xls`), CSV, and TSV** file comparisons. Direct database-to-database diff testing is planned for the next testing phase.

---

## Architecture Overview

```text
┌──────────────────────────────────────────────┐
│           Docker Network (oyon_internal)     │
│                                              │
│  ┌──────────────┐                            │
│  │   Frontend   │ (Nginx / Vite)             │
│  └──────┬───────┘                            │
│         │ /api, /health                      │
│         ▼                                    │
│  ┌──────────────┐       ┌─────────────────┐ │
│  │   Oyon API   │──────▶│   PostgreSQL    │ │
│  │   (.NET 8)   │       │ (postgres_data) │ │
│  └──────┬───────┘       └─────────────────┘ │
│         │                                    │
└─────────┼────────────────────────────────────┘
          │ read-only mount
          ▼
   ./secrets/oyon-kek.key
   (Outside PostgreSQL & Git)
```

### Project Structure

```text
oyon/
├── src/
│   ├── Oyon.Api/               # ASP.NET Core Web API, controllers, /health
│   ├── Oyon.Application/       # Use cases, IKeyManagementProvider, ICredentialEncryptionService
│   ├── Oyon.Domain/            # Domain entities & EncryptedCredential value object
│   ├── Oyon.Infrastructure/    # LocalKeyManagementProvider, AES-256-GCM, Npgsql persistence
│   └── Oyon.ComparisonEngine/  # Diff checker engine boundary
├── frontend/                   # React + TypeScript + Vite UI
├── tests/
│   ├── Oyon.UnitTests/         # AES-256-GCM & envelope encryption security tests
│   └── Oyon.IntegrationTests/  # API secret-leakage & health endpoint tests
├── docker/
│   ├── api/Dockerfile          # Multi-stage .NET 8 Dockerfile (dev & final non-root)
│   └── frontend/
│       ├── Dockerfile          # Multi-stage Node 18 -> unprivileged Nginx
│       └── nginx.conf          # Reverse proxy for /api and /health
├── secrets/
│   ├── .gitkeep
│   └── README.md
├── .env.example
├── .gitignore
├── .dockerignore
├── docker-compose.yml          # Base / production-oriented configuration
└── docker-compose.override.yml # Local development overrides (hot reload & dev ports)
```

---

## Quick Start (Local Development)

### 1. Create Environment Configuration

```bash
cp .env.example .env
```

Edit `.env` and replace `POSTGRES_PASSWORD=CHANGE_ME_LOCAL_DEV_ONLY` with a local password.

### 2. Generate the Local KEK Secret

The `api` container requires a 256-bit (32-byte) Local Key Encryption Key at `secrets/oyon-kek.key`.

**Linux / macOS / Git Bash:**
```bash
openssl rand -base64 32 > secrets/oyon-kek.key
chmod 600 secrets/oyon-kek.key
```

**PowerShell (Windows):**
```powershell
$bytes = New-Object byte[] 32
[System.Security.Cryptography.RandomNumberGenerator]::Fill($bytes)
[System.IO.File]::WriteAllText("secrets/oyon-kek.key", [Convert]::ToBase64String($bytes))
```

### 3. Start the Stack

```bash
docker compose up -d
```

- **Frontend:** `http://localhost:3000`
- **API:** `http://localhost:8080` (dev mode via `docker-compose.override.yml`)
- **Health Check:** `http://localhost:8080/health`
- **PostgreSQL:** `localhost:5432` (exposed only in `docker-compose.override.yml`)

---

## Development vs. Production Configuration

| Aspect | Development (`docker compose up -d`) | Production (`docker compose -f docker-compose.yml up -d`) |
| :--- | :--- | :--- |
| **Compose files** | Loads `docker-compose.yml` + `docker-compose.override.yml` | Loads `docker-compose.yml` only |
| **API image** | `.NET 8 SDK` (`dotnet watch` hot reload) | Minimal `aspnet:8.0-alpine`, non-root `$APP_UID`, read-only rootfs |
| **Frontend image** | `node:18-alpine` Vite HMR server | `nginxinc/nginx-unprivileged:1.27-alpine` static bundle |
| **PostgreSQL port** | `5432` exposed on host for debugging | **Not exposed** outside `oyon_internal` network |
| **API port** | `8080` exposed on host | Internal only; accessed via `frontend` Nginx proxy |

---

## Credential Security & Future KMS Compatibility

Oyon uses **envelope encryption** with **AES-256-GCM**:
1. A unique 256-bit **DEK** and unique 96-bit **nonce** are generated per credential via `RandomNumberGenerator`.
2. The credential plaintext is encrypted with the DEK using `System.Security.Cryptography.AesGcm` (128-bit authentication tag).
3. The DEK is wrapped by `IKeyManagementProvider` (`LocalKeyManagementProvider` in MVP) using the Local KEK.
4. PostgreSQL stores only ciphertext, wrapped DEK, nonce, authentication tag, and key version. Plaintext credentials are never persisted, logged, or returned by APIs.
5. Only the `api` container mounts `./secrets/oyon-kek.key` (`read_only: true`). Neither `postgres` nor `frontend` has access to it.

### Migrating to Cloud KMS or Vault / OpenBao

To evolve to Google Cloud KMS, HashiCorp Vault, or OpenBao, implement `IKeyManagementProvider` (`WrapKeyAsync` / `UnwrapKeyAsync`) and swap the DI registration in `Oyon.Infrastructure/DependencyInjection.cs`. No changes are needed in `Oyon.Domain`, `Oyon.Application`, `Oyon.ComparisonEngine`, or API contracts.

---

## Backup and Recovery

### PostgreSQL Backup

```bash
docker compose exec -T postgres pg_dump -U "$POSTGRES_USER" -d "$POSTGRES_DB" -Fc > oyon-db-backup.dump
```

### PostgreSQL Restore

```bash
cat oyon-db-backup.dump | docker compose exec -T postgres pg_restore -U "$POSTGRES_USER" -d "$POSTGRES_DB" --clean --if-exists
```

### KEK Backup

Back up `secrets/oyon-kek.key` to an encrypted, access-controlled location **separate from your PostgreSQL backups** (e.g., an encrypted password manager or offline vault).

> [!CAUTION]
> **Critical Recovery Warning:** If a PostgreSQL backup exists **but `secrets/oyon-kek.key` is permanently lost**, all encrypted external database credentials in PostgreSQL become **permanently unrecoverable**. Restoring PostgreSQL alone is not sufficient.

---

## MVP Security Limitations

- Local KEK is stored as a file on the Docker host; host-root compromise exposes the KEK.
- Automated key rotation and multi-tenant user authentication/RBAC are deferred to post-MVP phases.
- TLS termination in front of `frontend` (e.g., Caddy, Traefik, or cloud load balancer) should be added before exposing Oyon over a public network.

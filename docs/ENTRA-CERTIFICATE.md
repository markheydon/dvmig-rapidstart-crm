# Entra certificate authentication for Dataverse

## When to use this guide

Use this guide to connect **dvmig.Cli** to RapidStart CRM **source** and D365 **target** environments with a single Entra app registration and certificate, as described in [ADR-0002](../adr/adr-0002-entra-certificate-auth.md).

## Prerequisites

- Application Administrator (or equivalent) in Microsoft Entra ID to register the app and upload a certificate.
- Power Platform administrator access to create **application users** and **custom security roles** in both environments.
- In the [Dev Container](../.devcontainer/devcontainer.json): `az`, `sv` ([solo-dev-vault](https://github.com/markheydon/solo-dev-vault)), `pac`, and `jq` (via [dev-agent-tools](https://markheydon.github.io/devcontainer-features/features/dev-agent-tools/)).
- Key Vault `kv-mheydon1973-misc` with secrets listed in [solo-vault.json](../solo-vault.json). Your signed-in Entra user needs permission to read those secrets (for example Key Vault Secrets User).

## Key Vault secrets

Create these secret **names** (values are never committed):

| Secret name | Maps to environment variable |
| --- | --- |
| `dvmig-entra-client-id` | `DVMIG_CLIENT_ID` |
| `dvmig-entra-cert-thumbprint` | `DVMIG_CERT_THUMBPRINT` |
| `dvmig-source-url` | `DVMIG_SOURCE_URL` |
| `dvmig-target-url` | `DVMIG_TARGET_URL` |
| `dvmig-certificate-path` | `DVMIG_CERTIFICATE_PATH` (optional) |
| `dvmig-certificate-password` | `DVMIG_CERTIFICATE_PASSWORD` (optional) |

Guided setup in **Settings** prefills URL, client ID, and thumbprint from the `DVMIG_*` variables above when you start the CLI via `sv run`.

Optional overrides for `scripts/entra/` (not stored in `solo-vault.json` by default):

| Variable | Default | Used by |
| --- | --- | --- |
| `DVMIG_CERT_BASENAME` | `dvmig-entra` | `new-certificate.sh` (output file names under `.local/entra/`) |
| `DVMIG_CERT_YEARS` | `2` | `new-certificate.sh` |
| `DVMIG_ENTRA_APP_NAME` | `dvmig RapidStart CRM` | `register-app.sh` |
| `DVMIG_SOURCE_APP_ROLE` | `dvmig Source Reader` | `assign-application-users.sh` |
| `DVMIG_TARGET_APP_ROLE` | `dvmig Target Writer` | `assign-application-users.sh` |

## Security roles (create before application users)

Create both roles in each environment (or export from a solution). Names must match the scripts unless you override `DVMIG_SOURCE_APP_ROLE` / `DVMIG_TARGET_APP_ROLE`.

### dvmig Source Reader (source environment)

Organisation-level **Read** on: `account`, `contact`, `task`, `email`, `phonecall`, `appointment`, `systemuser`, `savedquery`. No create, write, delete, assign, share, or **Act on Behalf of Another User**.

### dvmig Target Writer (target environment)

Organisation-level **Create**, **Read**, **Write**, **Append**, **Append To** on: `account`, `contact`, `task`, `email`, `phonecall`, `appointment`, and **`dm_migrationfailure`** (failure logging). **Delete** on **`dm_migrationfailure`** only (clears the failure log from the CLI). **Read** on `systemuser`; miscellaneous privilege **Act on Behalf of Another User**. Table **data** privileges are enough; the sync application user does **not** need metadata privileges such as **Read Entity** (`prvReadEntity`).

Add **`dm_migrationfailure`** to this role **after** the table exists. Creating the table does not grant the sync application user access; update the role in the maker portal or redeploy a solution that includes the role definition ([Install DVMig components](INSTALL-DVMIG-COMPONENTS.md)).

Do not grant **System Administrator** or **System Customizer** for steady-state sync.

Provisioning `dm_migrationfailure` is a separate step before the first sync. It requires metadata privileges that **Target Writer** does not include. In the Dev Container you keep the **certificate** target connection; elevate the **application user** briefly (see [Install DVMig components](INSTALL-DVMIG-COMPONENTS.md)). CLI OAuth is not required and is often impractical in the container.

## Target schema before sync

Complete [Install DVMig components](INSTALL-DVMIG-COMPONENTS.md) after application users exist and before programme sync. The programme currently uses a temporary **System Customizer** role on the target application user for that install; a repository solution package is planned but not shipped yet.

## Steps

### 1. Create a certificate

```bash
bash scripts/entra/new-certificate.sh
```

Files land under `.local/entra/` (gitignored). Store the thumbprint in Key Vault `dvmig-entra-cert-thumbprint`.

### 2. Register the Entra app

```bash
az login
bash scripts/entra/register-app.sh
```

The script uploads `.local/entra/dvmig-entra.pem` by default. Pass another public PEM path as the first argument if needed.

Add the printed application ID to Key Vault secret `dvmig-entra-client-id`.

### 3. Import the PFX into the devcontainer store (Linux)

After `az login` and with secrets available:

```bash
sv run dotnet run --project scripts/entra/import-certificate -- .local/entra/dvmig-entra.pfx
```

The devcontainer persists `~/.dotnet/corefx/cryptography/x509stores` so thumbprint-based connection strings work without a `CertificatePath` on every run.

### 4. Create application users

Authenticate **pac** separately for each environment URL. Your signed-in user needs Power Platform administrator rights (or equivalent) in **both** environments:

```bash
pac auth create --environment "https://your-target.crm.dynamics.com"
pac auth create --environment "https://your-source.crm.dynamics.com"
sv run bash scripts/entra/assign-application-users.sh
```

Ensure `DVMIG_SOURCE_URL`, `DVMIG_TARGET_URL`, and `DVMIG_CLIENT_ID` are set via `sv run` (from Key Vault).

### 5. Configure and run the CLI

```bash
az login
sv run dotnet run --project src/dvmig.Cli -c Release --no-build
```

In **Settings**, use **certificate guided setup** for source and target URLs. Persisted settings store thumbprint connection strings only (the CLI strips `CertificatePath` before save). At runtime, `DVMIG_CERTIFICATE_PATH` supplies the PFX when the saved string has no path, or import the PFX into the devcontainer store (step 3).

Example persisted connection string:

```text
AuthType=Certificate;Url=https://contoso.crm.dynamics.com;ClientId=<app-id>;Thumbprint=<thumbprint>;
```

OAuth and client secret strings still work for other workflows ([CLI guide](CLI-GUIDE.md)).

## Troubleshooting

- **Thumbprint not found**: Import the PFX (`import-certificate`) or set `DVMIG_CERTIFICATE_PATH` to the PFX file.
- **Access denied on source writes**: Expected with **dvmig Source Reader**; use an interactive connection for **Generate Sample Data** only in non-production.
- **Target sync fails on impersonation**: Confirm **Act on Behalf of Another User** on **dvmig Target Writer** and that target users have rights on the records being created.
- **Failure logging or View Recorded Migration Failures fails after install**: Add **Create**, **Read**, **Write**, and **Delete** on **`dm_migrationfailure`** to **dvmig Target Writer** ([Install DVMig components](INSTALL-DVMIG-COMPONENTS.md)).
- **`sv run` fails**: Run from the repository root (`solo-vault.json` present), run `az login`, and confirm Key Vault RBAC and secret names.
- **`pac admin assign-user` fails**: Create the named security role in that environment first.
- **`prvCreateEntity` during Install DVMig Components**: Expected when the certificate connection maps to **Target Writer** only. Follow [Install DVMig components](INSTALL-DVMIG-COMPONENTS.md).

## Further reading

- [Install DVMig components](INSTALL-DVMIG-COMPONENTS.md)
- [CLI guide](CLI-GUIDE.md)
- [Migration runbook](MIGRATION-RUNBOOK.md)
- [Solo Dev Vault product model](https://github.com/markheydon/solo-dev-vault/blob/main/docs/explanation/product.md)
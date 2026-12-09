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
| `DVMIG_METADATA_APP_ROLE` | `Basic User` | `assign-application-users.sh` (metadata read; see below) |

## Security roles (create before application users)

Create both roles in each environment (or export from a solution). Names must match the scripts unless you override `DVMIG_SOURCE_APP_ROLE` / `DVMIG_TARGET_APP_ROLE`.

### dvmig Source Reader (source environment)

Organisation-level **Read** on: `account`, `contact`, `task`, `email`, `phonecall`, `appointment`, `systemuser`, `savedquery`. No create, write, delete, assign, share, or **Act on Behalf of Another User**.

**Metadata (required for sync):** organisation-level **`prvReadEntity`** and usually **`prvReadAttribute`** (see [Metadata privileges for application users](#metadata-privileges-for-application-users)). Table **Read** on `account` / `contact` is not enough.

### dvmig Target Writer (target environment)

Organisation-level **Create**, **Read**, **Write**, **Append**, **Append To** on: `account`, `contact`, `task`, `email`, `phonecall`, `appointment`, and **`dm_migrationfailure`** (failure logging). **Delete** on **`dm_migrationfailure`** only (clears the failure log from the CLI). **Read** on `systemuser`; miscellaneous privilege **Act on Behalf of Another User**.

**One-off RapidStart to D365 copy (`dvmig.RsToD365`, same target org):** add organisation-level privileges on:

| Table | Logical name | Minimum for the tool |
| --- | --- | --- |
| Case (D365) | `incident` | **Create**, **Read**, **Write**, **Append**, **Append To** |
| Opportunity (D365) | `opportunity` | **Create**, **Read**, **Write**, **Append**, **Append To** |
| Note | `annotation` | **Read**, **Write** (re-parent `objectid`) |
| RapidStart Case | `fw_case` | **Read**, **Write** (stamp `MIGRATED` on success) |
| RapidStart Opportunity | `fw_opportunity` | **Read**, **Write** (stamp on success) |

Creating **opportunity** in a D365 Sales org often triggers reads on catalog tables even when the migration copies only core fields. If create fails with `prvReadProduct` on **`discounttype`** (Discount List), add organisation **Read** on **`discounttype`**. If further catalog errors appear, add **Read** on the named table (common examples: `product`, `pricelevel`, `uom`).

**Metadata (required for sync and failure-log checks):** same as source: **`prvReadEntity`** / **`prvReadAttribute`** at organisation depth ([Metadata privileges](#metadata-privileges-for-application-users)).

### Metadata privileges for application users

The sync engine calls `RetrieveEntity` and related metadata APIs. Errors name privileges such as **`prvReadEntity`** (privilege id `a3311f47-2134-44ee-a258-6774018d4bc3` is common across tenants). Those map to **table privileges on metadata tables**, not to **Read** on `account`, `contact`, or `msdyn_entityroutingconfiguration`.

Microsoft's [Entity metadata table](https://learn.microsoft.com/en-us/power-apps/developer/data-platform/reference/entities/entity) documents logical name **`entity`**, display name **Entity**, privilege **`prvReadEntity`**. Attribute metadata uses table **Field**, logical name **`attribute`**, privilege **`prvReadAttribute`**. They appear under the **Customization** group in the [Power Platform admin center](https://admin.powerplatform.microsoft.com) role editor (**Tables** tab), not under **Core Records**. Searching the role grid for "entity" often surfaces only business tables (for example **`msdyn_entityroutingconfiguration`**); that is expected and is the wrong row.

**Recommended (programme default):** assign the out-of-box **Basic User** security role to each **application user** **in addition to** **dvmig Source Reader** or **dvmig Target Writer**. Roles are cumulative; **Basic User** is the usual fix when an integration app hits `prvReadEntity` and your custom role only lists business tables. Do this in **both** environments (source and target). This avoids hunting for the hidden **Customization** rows if your editor does not show them on custom roles.

1. [Power Platform admin center](https://admin.powerplatform.microsoft.com) → **Manage** → **Environments** → select environment → **Settings** → **Users + permissions** → **Application users**.
2. Open the **dvmig RapidStart CRM** application user → **Manage security roles**.
3. Enable **Basic User** plus the programme role (**dvmig Source Reader** or **dvmig Target Writer**) → **Save**.
4. Repeat for the other environment.

Review **Basic User** in your tenant if the source must stay strictly read-only on business data; privileges are cumulative with **dvmig Source Reader**. Programme owners accept **Basic User** for metadata, or grant the metadata privileges explicitly using the manual path below.

**Manual path (when the Customization group is visible):** edit the programme role only in the **admin center** role editor (not a shortened maker view). **Tables** tab → expand category **Customization** → filter **All privileges** → set organisation **Read** on:

| Display name | Logical name | Privilege (API name) |
| --- | --- | --- |
| Entity | `entity` | `prvReadEntity` |
| Field | `attribute` | `prvReadAttribute` |

**Copy path:** open out-of-box **System Customizer** in the same editor. If **Customization** → **Entity** / **Field** appear there, use **Copy table permissions** onto **dvmig Source Reader** / **dvmig Target Writer**, then remove any permissions you did not intend to copy (aim for **Read** only).

**Verify (optional):** as an admin, call Web API `RetrieveUserPrivilegeByPrivilegeName` for the application user's `systemuserid` with `PrivilegeName='prvReadEntity'`. Empty result means metadata read is still missing.

| You already set | Does not grant |
| --- | --- |
| Core Records → Account → Read | `prvReadEntity` |
| Core Records → Contact → Read | `prvReadAttribute` |
| Search "entity" → `msdyn_entityroutingconfiguration` | metadata **Entity** (`entity`) |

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

The assign script applies **two** roles per environment: the programme role (`dvmig Source Reader` / `dvmig Target Writer`) and **`Basic User`** (override with `DVMIG_METADATA_APP_ROLE`). If you assign roles only in the maker portal, select **both** on each application user; unchecking the programme role leaves only metadata access and sync will report zero source records.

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
- **`prvReadEntity` during sync or maintenance**: Assign **Basic User** to the application user on that environment, or add **Customization** **Entity** / **Field** read privileges (see [Metadata privileges for application users](#metadata-privileges-for-application-users)).
- **Sync completes instantly with “No records found” for every entity**: Confirm **Settings** source URL is the RapidStart environment that holds data. In **Application users**, verify **both** **dvmig Source Reader** and **Basic User** are selected (roles are cumulative; **Basic User** alone cannot read all programme rows). Use **Test Connection** on source and target after changes.
- **`sv run` fails**: Run from the repository root (`solo-vault.json` present), run `az login`, and confirm Key Vault RBAC and secret names.
- **`pac admin assign-user` fails**: Create the named security role in that environment first.
- **`prvCreateEntity` during Install DVMig Components**: Expected when the certificate connection maps to **Target Writer** only. Follow [Install DVMig components](INSTALL-DVMIG-COMPONENTS.md).

## Further reading

- [Install DVMig components](INSTALL-DVMIG-COMPONENTS.md)
- [CLI guide](CLI-GUIDE.md)
- [Migration runbook](MIGRATION-RUNBOOK.md)
- [Solo Dev Vault product model](https://github.com/markheydon/solo-dev-vault/blob/main/docs/explanation/product.md)
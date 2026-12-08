# How to install DVMig components on the target

## When to use this guide

Use this guide before the first sync when the target must log failures to `dm_migrationfailure`. **Maintenance → Install DVMig Components** in `dvmig.Cli` creates that table and its columns via Dataverse metadata APIs.

Programme operators in the [Dev Container](../.devcontainer/devcontainer.json) use **certificate** authentication only ([Entra certificate guide](ENTRA-CERTIFICATE.md), [ADR-0002](../adr/adr-0002-entra-certificate-auth.md)). You do **not** need CLI OAuth or a browser redirect on the container. You **do** need an identity with **customization** privileges for the install step.

## Prerequisites

- Target environment URL and a working **certificate** target connection in the CLI (same Entra app as sync).
- Power Platform administrator access (or equivalent) to change **application user** security roles in the target environment.
- **dvmig Target Writer** already assigned to the target application user for day-to-day sync.

## Why Target Writer alone fails

**dvmig Target Writer** grants data privileges on programme business tables plus **Act on Behalf of Another User**. It does **not** include **Create Entity** (`prvCreateEntity`) or related metadata privileges.

Install provisions schema in [`EnvironmentService`](../src/dvmig.Core/Provisioning/EnvironmentService.cs): `CreateEntityRequest`, `CreateAttributeRequest`, then `PublishAllXmlRequest`. If the target connection authenticates as the application user with **Target Writer** only, Dataverse returns a security error similar to:

```text
SecLib::CheckPrivilege failed … PrivilegeName: prvCreateEntity
```

The same limitation applies if sync offers to install components automatically when `dm_migrationfailure` is missing.

## Supported approach today: temporary System Customizer on the application user

Until a packaged solution ships with this repository (see [Future: solution install](#future-solution-install)), the programme accepts the risk of a short-lived broader role on the **same** application user used for certificate sync.

1. In **Power Platform admin center**, open the **target** environment → **Settings** → **Users + permissions** → **Application users**.
2. Open the application user for your Entra app (for example **dvmig RapidStart CRM**).
3. **Add** the **System Customizer** security role. Keep **dvmig Target Writer** assigned.
4. From the Dev Container, with the unchanged certificate target connection, run **Maintenance → Install DVMig Components**.
5. When install completes, **remove System Customizer** from that application user so steady-state sync runs with **Target Writer** only.
6. Update security role **dvmig Target Writer**: add organisation-level **Create**, **Read**, **Write**, and **Delete** on table **`dm_migrationfailure`** (see [Entra certificate guide](ENTRA-CERTIFICATE.md)). Without this step, sync may run but failure logging and **View Recorded Migration Failures** will fail with privilege errors.
7. Record the change in your programme log (who elevated, when, and when the role was removed).

Do **not** leave **System Customizer** on the sync application user longer than needed. Do **not** grant **System Administrator** for this step unless your organisation already mandates it for schema work.

### Uninstall

**Maintenance → Uninstall DVMig Components** deletes entity metadata and also requires customization privileges (for example **Delete Entity** and publish). Use the same temporary **System Customizer** pattern if uninstall is required from the CLI.

## Alternative: provision in the maker portal

A Power Platform admin can create the table in [make.powerapps.com](https://make.powerapps.com) (or deploy schema from another solution) and publish. You must still add **`dm_migrationfailure`** privileges to **dvmig Target Writer** as above before certificate sync can create or read failure rows.

Match the schema the tool expects:

| Logical name | Type | Notes |
| --- | --- | --- |
| `dm_migrationfailure` | Table | User-owned; display name **DVMig Failure** / **DVMig Failures** |
| `dm_name` | Text (100) | Primary name column |
| `dm_sourceid` | Text (200) | Source Record ID |
| `dm_entitylogicalname` | Text (200) | Entity Logical Name |
| `dm_errormessage` | Multiline text | Error Message |
| `dm_timestamp` | Date and time | Failure Timestamp |

## Verification

1. In the target environment, confirm table **DVMig Failures** (`dm_migrationfailure`) exists under **Tables**.
2. In the CLI, **Test Connection** on the target with the certificate string and **Target Writer** only (no **System Customizer**).
3. Confirm **dvmig Target Writer** includes **Create**, **Read**, **Write**, and **Delete** on **`dm_migrationfailure`**.
4. Start **Synchronization → Sync Recommended** (or a small test sync). The tool should not prompt to install components. After a deliberate test failure (optional), **Maintenance → View Recorded Migration Failures** should list rows without access errors.

## Future: solution install

The preferred long-term approach is an **unmanaged or managed solution** in this repository that ships together:

- Table **`dm_migrationfailure`** and its columns
- Security role **dvmig Target Writer** (or a dedicated failure-log role) with the **`dm_migrationfailure`** privileges already set

Operators could then import with `pac solution import` or via the maker portal and assign the role to the application user without a separate metadata elevation step or manual role edit.

That solution is **not** part of the repository yet. Until it is, use the **System Customizer** workaround for schema, then **manually extend Target Writer** for data access, and accept the operational risk documented in your change log.

## Troubleshooting

- **`prvCreateEntity` / CheckPrivilege failed** during install: Confirm **System Customizer** (or equivalent) is on the **application user** behind the certificate connection, not only on an interactive human account.
- **Install succeeded but sync still prompts for components**: Publish completed in the environment; retest connection. Confirm column logical names match the table above.
- **Sync runs but failures are not logged** (errors in the Serilog file about logging migration failures): **Target Writer** is missing **Create** (or **Write**) on **`dm_migrationfailure`**. Update the role and retry.
- **View Recorded Migration Failures** fails or shows access denied: Add **Read** on **`dm_migrationfailure`**. **Clear failure log** needs **Delete**.
- **Uninstall blocked by dependencies**: Clear failure rows (**Maintenance → View Recorded Migration Failures**) and remove solution or app references to the table before retrying.

## Further reading

- [Entra certificate guide](ENTRA-CERTIFICATE.md)
- [Migration runbook](MIGRATION-RUNBOOK.md)
- [CLI guide](CLI-GUIDE.md)
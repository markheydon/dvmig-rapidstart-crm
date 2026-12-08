# Migration runbook (RapidStart programme)

## When to use this guide

Use this checklist when running or rehearsing a **source RapidStart CRM** to **target D365 Sales / Customer Service** data sync with this repository. It assumes you run the tool via the CLI only ([ADR-0001](../adr/adr-0001-net10-cli-only.md)).

For menu detail and connection strings, see the [CLI guide](CLI-GUIDE.md).

## Prerequisites

- .NET SDK version pinned in [global.json](../global.json).
- Entra **application users** and certificate connection strings for **source** and **target** ([Entra certificate guide](ENTRA-CERTIFICATE.md); no secret values in git).
- Approvals for writing to the target environment and for any source-side test data operations.
- Understanding that **created-by / modified-by** are mapped on sync; **created-on / modified-on** follow Dataverse defaults on the target (no audit-preservation plug-in in this fork).

## Pre-flight

1. Clone [markheydon/dvmig-rapidstart-crm](https://github.com/markheydon/dvmig-rapidstart-crm) and confirm CI-equivalent build:

   ```bash
   dotnet build dvmig.slnx -c Release -warnaserror
   ```

2. Start the CLI:

   ```bash
   dotnet run --project src/dvmig.Cli -c Release --no-build
   ```

3. Run `az login` and start the CLI with `sv run` when using Key Vault secrets ([Entra certificate guide](ENTRA-CERTIFICATE.md)). Open **Settings**, configure source and target (certificate guided setup), then **Test Connection** for each environment.

4. Assign **Basic User** to each **application user** together with the programme role in **both** environments, or grant **Customization** metadata read privileges manually ([Entra certificate guide](ENTRA-CERTIFICATE.md#metadata-privileges-for-application-users)).

5. On the **target**, ensure `dm_migrationfailure` exists and **dvmig Target Writer** can use it for failure logging. Follow [Install DVMig components](INSTALL-DVMIG-COMPONENTS.md): temporarily add **System Customizer** to the **target application user**, run **Maintenance → Install DVMig Components**, remove **System Customizer**, then add **Create**, **Read**, **Write**, and **Delete** on **`dm_migrationfailure`** to **Target Writer**. Pre-flight install is preferable so schema and role changes are explicit in your change log; sync-time auto-install uses the same metadata APIs and fails under **Target Writer** alone.

   Greenfield targets should use **Install DVMig Components** (or maker-portal equivalent) only. If the environment was previously used with upstream dvmig, legacy `dm_sourcedata` rows or an audit-preservation plug-in registration may still be present. This fork does not write `dm_sourcedata`; uninstall here removes `dm_migrationfailure` but not every legacy artefact. When programme sign-off requires ADR-0001 timestamp semantics only, remove stale plug-in registration and `dm_sourcedata` data manually before cutover.

## Sync execution

1. Prefer **Synchronization → Sync Recommended** for the programme default entity set (`account`, `contact`, `task`, `email`, `phonecall`, `appointment`). Use **Sync Selected** when you need a subset.

2. After a successful initial pass, use **Re-sync Recommended** or **Re-sync Selected** only when you intentionally want to ignore prior sync state and force updates.

3. Review **Maintenance → View Recorded Migration Failures** before sign-off; resolve or document remaining rows.

4. Record the CLI build identity (MinVer tag or commit) and environment URLs in your programme change log.

## Programme-specific steps

See [GOALS.md](../GOALS.md) for full programme scope. Summary for operators:

### Environments

| Role | Footprint |
| --- | --- |
| **Source** | RapidStart CRM on Dataverse (no full D365 Sales product-catalog footprint). |
| **Target** | Intended end state: RapidStart CRM plus **Dynamics 365 Sales** and **Customer Service**. |

The source attribute set is usually smaller than the target. Sync retrieves from the source; target-only fields may stay empty until set in the target apps.

### Data in scope

- Migrate only **open** records at cutover for **every** synced table (`statecode` 0 where the entity supports state).
- **Inactive**, **deactivated**, and closed historical rows are **out of scope** on all entities.
- Sign off using **in-scope** counts (active/open views or filtered queries), not raw org totals.

### Re-runs

A second sync with `ForceResync` off skips rows whose ids already exist on the target. Progress counters reflect **attempted** rows only, not every source id. Use **Re-sync** only when you intend to force updates.

### Diagnostics

Use [Account sync probe](SYNC-PROBE.md) to rehearse a single entity without the full CLI UI. Source preflight counts in the probe match the open-only sync filter.

Entity mappings, cutover windows, validation queries, and formal sign-off criteria beyond the above are tracked under [GOALS.md](../GOALS.md) G3. Extend this section or link to approved external runbook material as programme decisions land.

## Data management (non-production only)

- **Generate Sample Data** affects the **source** environment.
- **Wipe Data on Target** removes data on the **target** only. Treat it as destructive; confirm environment and backups before use.

## Troubleshooting

- Connection failures: verify certificate thumbprint or PFX import, Entra app and application users, and security roles ([Entra certificate guide](ENTRA-CERTIFICATE.md)).
- Install or uninstall component failures (`prvCreateEntity`, etc.): [Install DVMig components](INSTALL-DVMIG-COMPONENTS.md).
- Sync or maintenance fails with `prvReadEntity`: Add organisation **Read Entity** to both programme roles per environment ([Entra certificate guide](ENTRA-CERTIFICATE.md)).
- Repeated failures on one entity: inspect `dm_migrationfailure` rows and the Serilog log paths in the [CLI guide](CLI-GUIDE.md#logging).
- **Account Contact subgrid empty after contact sync succeeded:** standard links use `contact.parentcustomerid`. Re-run sync (not force re-sync) updates existing target rows with the same GUID; earlier builds skipped rows that already existed on the target. Use SyncProbe `--diagnose-relationship <accountId> <contactId>` to compare source and target.
- **Task sync fails on `fw_case` / `fw_opportunity`:** open tasks often regard RapidStart **Case** (`fw_case`) or **Opportunity** (`fw_opportunity`). Until those tables are in scope, the engine strips `regardingobjectid` when dependency resolution or privileges block the regarding row (`StripMissingDependencies` is on by default in the CLI). To migrate regarding intact, add **Read** (source) and **Read/Write** (target) on those tables to the application user roles and include cases in the sync plan.
- Questions about upstream engine behaviour: [danielsolin/dvmig](https://github.com/danielsolin/dvmig). Questions about this fork: [SUPPORT.md](../SUPPORT.md).
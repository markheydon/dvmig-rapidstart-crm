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

1. Prefer **Synchronization → Sync RapidStart CRM** for a full programme rehearsal: Recommended entities plus `fw_case` and `fw_opportunity` (business process flow tables are excluded). Use **Sync Recommended** when you only need parties and activities, or **Sync Selected** for a subset. **Sync Selected** and **Sync View** can include inactive non-activity rows when you answer **Yes** to **Include inactive records?**; presets stay open-only.

2. After a successful initial pass, use **Re-sync RapidStart CRM**, **Re-sync Recommended**, or **Re-sync Selected** only when you intentionally want to ignore prior sync state and force updates.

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

- Migrate only **open** records at cutover on **non-activity** tables (`statecode` 0 where the entity supports state).
- **Activities** (email, task, phone call, appointment, and so on) migrate all rows; completed activity state is normal.
- **Inactive**, **deactivated**, and closed historical rows are **out of scope** on non-activity tables.
- Sign off using **in-scope** counts (active/open views or filtered queries for parties; activity sets tied to migrated records), not raw org totals.

### Re-runs

A second sync with `ForceResync` off skips rows whose ids already exist on the target. Progress counters reflect **attempted** rows only, not every source id. Use **Re-sync** only when you intend to force updates.

### Diagnostics

Use [Account sync probe](SYNC-PROBE.md) to rehearse a single entity without the full CLI UI. Source preflight counts in the probe match the open-only sync filter.

### One-off RapidStart Case and Opportunity to Dynamics 365

When **fw_case** and **fw_opportunity** rows already exist in the **target** org and you need native **incident** and **opportunity** rows with activities and notes re-parented (not a cross-environment sync), use **dvmig.RsToD365**:

```bash
dotnet run --project src/dvmig.RsToD365 -c Release --no-build
```

- Uses the saved **target** connection string from **dvmig.Cli** Settings (same folder as `settings.json`).
- Default is **dry-run** (lists planned creates and resumes only). Pass **`--apply`** to write.
- Processes **open** RapidStart rows only (`statecode` 0). Activities and notes are not filtered by state.
- On full success, prefixes the RapidStart primary name with **`MIGRATED `**; re-runs skip those rows. Failures leave the name unchanged so the next run retries.
- Resume state is stored in `rs-to-d365-progress.json` next to settings so a partial run does not create duplicate Dynamics rows.
- The tool uses the **target** application user (**dvmig Target Writer** plus **Basic User**). Extend **Target Writer** with D365 **Case** (`incident`), **Opportunity**, **`annotation`**, and RapidStart **`fw_case`** / **`fw_opportunity`** privileges before **`--apply`**. See [Entra certificate guide](ENTRA-CERTIFICATE.md#dvmig-target-writer-target-environment).

Entity mappings, cutover windows, validation queries, and formal sign-off criteria beyond the above are tracked under [GOALS.md](../GOALS.md) G3. Extend this section or link to approved external runbook material as programme decisions land.

## Data management (non-production only)

- **Generate Sample Data** affects the **source** environment.
- **Wipe Data on Target** removes data on the **target** only. Choose **All RapidStart CRM Entities** to match the RapidStart sync preset, or **All Recommended Entities** for the smaller default set. Treat wipe as destructive; confirm environment and backups before use.

## Troubleshooting

- Connection failures: verify certificate thumbprint or PFX import, Entra app and application users, and security roles ([Entra certificate guide](ENTRA-CERTIFICATE.md)).
- Install or uninstall component failures (`prvCreateEntity`, etc.): [Install DVMig components](INSTALL-DVMIG-COMPONENTS.md).
- Sync or maintenance fails with `prvReadEntity`: Add organisation **Read Entity** to both programme roles per environment ([Entra certificate guide](ENTRA-CERTIFICATE.md)).
- Repeated failures on one entity: inspect `dm_migrationfailure` rows and the Serilog log paths in the [CLI guide](CLI-GUIDE.md#logging).
- **Account fails on `customertypecode` outside valid range (for example `792510001`):** RapidStart source option values are remapped during sync; `792510001` is written as **`12`** on the target. Rebuild the CLI from an up-to-date checkout and re-sync the account.
- **Contact or account fails on `fw_*` attribute not on target:** the source org may still list RapidStart columns (for example `fw_oppviewmode` or `fw_reportsto`) that were never published to production. Programme design assumes production is the richer target (see [GOALS.md](../GOALS.md)); when specific `fw_*` columns exist only on source, sync omits them from retrieve and create payloads. Rebuild the CLI from an up-to-date checkout and re-run; import the same solution onto production if those fields must exist there.
- **Account Contact subgrid empty after contact sync succeeded:** standard links use `contact.parentcustomerid`. Re-run sync (not force re-sync) updates existing target rows with the same GUID; earlier builds skipped rows that already existed on the target. Use SyncProbe `--diagnose-relationship <accountId> <contactId>` to compare source and target.
- **Task sync fails on `fw_case` / `fw_opportunity`:** open tasks often regard RapidStart **Case** (`fw_case`) or **Opportunity** (`fw_opportunity`). Use **Sync RapidStart CRM** so those tables migrate before activities. Add **Read** (source) and **Read/Write** (target) on `fw_case` and `fw_opportunity` to the application user roles. If those tables are out of scope, the engine strips `regardingobjectid` when dependency resolution or privileges block the regarding row (`StripMissingDependencies` is on by default in the CLI).
- **`dvmig.RsToD365` fails with `prvCreateIncident`:** **Target Writer** does not include D365 **Case** by default. Add **Create** (and the other RsToD365 table privileges) on **`incident`** to **dvmig Target Writer**, publish, wait a minute for role cache, then re-run with **`--apply`**.
- **`dvmig.RsToD365` fails on `discounttype` / `prvReadProduct` when creating opportunity:** add organisation **Read** on **`discounttype`** (and any further catalog tables named in the error). See [Entra certificate guide](ENTRA-CERTIFICATE.md#dvmig-target-writer-target-environment).
- **`dvmig.RsToD365` and closed activities:** only **open** activities (`statecode` 0) are re-parented. Completed or cancelled rows stay regarding the RapidStart record; notes still move when the update succeeds.
- Questions about upstream engine behaviour: [danielsolin/dvmig](https://github.com/danielsolin/dvmig). Questions about this fork: [SUPPORT.md](../SUPPORT.md).
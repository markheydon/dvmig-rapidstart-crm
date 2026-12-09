# CLI guide

**Audience:** Operators and developers running **dvmig.Cli** for the RapidStart CRM derivative on **.NET 10**.

Engine credit: [**dvmig**](https://github.com/danielsolin/dvmig) by Daniel Solin. This fork is CLI-only and does not ship the XrmToolBox plugin or Dataverse audit-preservation plug-in ([ADR-0001](../adr/adr-0001-net10-cli-only.md)). It also does not publish upstream-style Windows CLI zip artefacts; see [plan/RELEASE.md](../plan/RELEASE.md).

## Prerequisites

- .NET SDK from [global.json](../global.json).
- Network access to source and target Dataverse environments.

## Build and run

```bash
git clone https://github.com/markheydon/dvmig-rapidstart-crm.git
cd dvmig-rapidstart-crm

dotnet build dvmig.slnx -c Release -warnaserror

dotnet run --project src/dvmig.Cli -c Release --no-build
```

Optional: use the [Dev Container](../.devcontainer/devcontainer.json) for a preconfigured .NET 10 environment.

## First-time configuration

Programme operators should use **Entra certificate** authentication ([Entra certificate guide](ENTRA-CERTIFICATE.md), [ADR-0002](../adr/adr-0002-entra-certificate-auth.md)). In the Dev Container:

```bash
az login
sv run dotnet run --project src/dvmig.Cli -c Release --no-build
```

1. Start the CLI and choose **Settings**.
2. Open **Source Connection String** or **Target Connection String**, then **Edit Connection**. Guided setup is the default when the saved string is empty or already uses `AuthType=Certificate`; accept the prompt or paste a full connection string instead.
3. Choose **Test Connection** in the same submenu before syncing.

`DVMIG_CERTIFICATE_PATH` and `DVMIG_CERTIFICATE_PASSWORD` apply only to certificate authentication connection strings. They are not injected into OAuth or client secret strings.

Example certificate connection string (after PFX import or with `DVMIG_CERTIFICATE_PATH`):

```text
AuthType=Certificate;Url=https://<your-instance>.crm.dynamics.com;ClientId=<app-id>;Thumbprint=<thumbprint>;
```

Interactive OAuth remains supported for ad hoc use:

```text
AuthType=OAuth;Url=https://<your-instance>.crm.dynamics.com;RedirectUri=http://localhost/;LoginPrompt=Auto;
```

Do not commit connection strings or secrets. Use Key Vault via [solo-vault.json](../solo-vault.json) and `sv run` for local development.

Settings are stored in a local JSON file:

- **Windows:** `%AppData%\dvmig\settings.json` (connection strings encrypted with DPAPI for the current user).
- **Linux and macOS:** `~/.dvmig/settings.json` (connection strings stored as plaintext in the file; restrict directory permissions and treat the path like any other secret on disk).

CI and Dev Containers run on Linux, so rehearse connectivity with the same at-rest behaviour you use in production.

## Logging

The CLI writes Serilog output to a daily rolling file under the application data folder (`Environment.SpecialFolder.ApplicationData`, not the settings path above):

- **Windows:** `%AppData%\dvmig\logs\dvmig.log` (and dated roll-over files in the same folder).
- **Linux:** `~/.local/share/dvmig/logs/dvmig.log` when `XDG_DATA_HOME` is unset.
- **macOS:** `~/Library/Application Support/dvmig/logs/dvmig.log`.

Debug output also goes to the debugger when one is attached. Use the log file when investigating sync errors alongside **Maintenance → View Recorded Migration Failures**.

## Typical sync flow

<figure>
  <img src="../assets/img/sync-recommended-run.png" alt="CLI during a sync recommended run" width="400" />
</figure>

For a programme-oriented checklist, see the [migration runbook](MIGRATION-RUNBOOK.md).

## Main menu reference

Menu labels match the terminal UI in `dvmig.Cli`.

### Synchronization

Before sync, the CLI validates that the target has the `dm_migrationfailure` schema required for failure logging. If not, it offers to run the same provisioning as **Install DVMig Components** automatically. That path needs Dataverse metadata privileges; it fails under certificate auth with **dvmig Target Writer** only. Provision the table first ([Install DVMig components](INSTALL-DVMIG-COMPONENTS.md)).

- **Sync Recommended:** Syncs non-system entities defined for the programme default set: `account`, `contact`, `task`, `email`, `phonecall`, `appointment`.
- **Sync RapidStart CRM:** Syncs the RapidStart programme preset: the Recommended set plus `fw_case` and `fw_opportunity` (parties first, then Case and Opportunity, then activities). Business process flow tables are not included.
- **Sync Selected:** Choose entities manually. After you confirm the entity list, the CLI asks **Include inactive records?** (default **No**). **No** keeps the programme **open-only** rule on non-activity entities; **Yes** includes inactive rows on those tables for that run only. Activities sync all rows either way.
- **Sync View:** Sync records from a view (personal and public views). After you pick the view, the same **Include inactive records?** prompt appears (default **No**). View filters still apply; when the answer is **No**, the programme **open-only** rule is also applied on non-activity entities (`statecode` 0 when the entity supports state). Use views for extra constraints; historic inactive party rows stay out of scope unless you answer **Yes** on the prompt.

By default, sync reads attributes from the **source** schema and applies records to the **target** schema. **Sync Recommended** and **Sync RapidStart CRM** always use **open-only** on non-activity entities (`SyncOptions.MigrateOpenRecordsOnly`, default on) without asking. Activities are not filtered by state. The sync plan screen states the scope rule before you confirm.
- **Re-sync Recommended** / **Re-sync RapidStart CRM** / **Re-sync Selected:** Same as above but ignores existing sync state and forces updates.

### Maintenance (target environment)

Maintenance actions use the **target** connection string (certificate application user in programme deployments).

- **Install DVMig Components:** Creates and publishes the `dm_migrationfailure` table for sync failure logging. Requires customization privileges (**Create Entity**, attributes, publish). See [Install DVMig components](INSTALL-DVMIG-COMPONENTS.md); Dev Container operators use the temporary **System Customizer** workaround on the application user, not CLI OAuth. After install, update **dvmig Target Writer** so the application user can **create**, **read**, and **delete** rows on that table during sync and maintenance.
- **Uninstall DVMig Components:** Removes `dm_migrationfailure` and related schema on the target; also requires customization privileges. Does not remove legacy upstream artefacts (for example `dm_sourcedata` or registered plug-ins). If uninstall fails because rows remain, clear recorded failures first (for example via **View Recorded Migration Failures**).
- **View Recorded Migration Failures:** Lists logged failures.

### Data Management

- **Generate Sample Data** (source): Seeds mock data on the source environment.
- **Wipe Data on Target:** Purges data on the **target** only. Presets: **All Recommended Entities**, **All RapidStart CRM Entities** (matches the RapidStart sync list), or **Select Specific Entities**. Destructive; confirm environment and backups first.

### Settings and exit

- **Settings:** Connection strings, parallelism, and related options.
- **Exit:** Closes the application.

## Further reading

- [Install DVMig components](INSTALL-DVMIG-COMPONENTS.md)
- [Documentation index](README.md)
- [Upstream dvmig](https://github.com/danielsolin/dvmig) for general engine design and features beyond this fork
- [SUPPORT.md](../SUPPORT.md) for issue reporting
# CLI GUIDE

<figure>
  <img src="/assets/img/sync-recommended-run.png" width="400px" />
</figure>

This RapidStart CRM fork is **CLI-only on .NET 10** and does not ship
upstream-style Windows CLI zips (see [plan/RELEASE.md](../plan/RELEASE.md)).
Clone the repository and run the CLI from source.

```console
# Clone this fork (upstream engine: https://github.com/danielsolin/dvmig)
git clone https://github.com/markheydon/dvmig-rapidstart-crm.git
cd dvmig-rapidstart-crm

# Requires the SDK pinned in global.json
dotnet build dvmig.slnx -c Release

# Run
dotnet run --project src/dvmig.Cli -c Release --no-build
```

### Usage

When running the app for the first time, start by selecting "Configuration"
on the main menu to set connection strings for Source and Target environments.

Example connection string:

```code
# Will open a login window in your default browser:
AuthType=OAuth;Url=https://<your-instance>.crm.dynamics.com;RedirectUri=http://localhost/;LoginPrompt=Auto;
```

You can also test the connection strings in the app to make sure they work.

### Main Menu

**Synchronization (🚀)**
   - **Sync Recommended:** Synchronizes `Account`, `Contact`, `Task`, `Email`,
     `PhoneCall` and `Appointment`.
   - **Sync Selected:** Allows manual entity selection.
   - **Sync View:** Sync records in a view.
   - **Re-sync:** Ignores sync state and forces an update of all records.

**Maintenance (🛠️)**
   - **Install dvmig Components:** Installs the `dm_migrationfailure` custom table for sync failure logging.
   - **Uninstall dvmig Components:** Removes the `dm_migrationfailure` table and related schema. Legacy upstream components (for example `dm_sourcedata` or registered plug-ins) are not removed.
   - **View Recorded Migration Failures:** Lists failure logs.

**Data Management (🧪)**
   - **Generate Sample Data:** Seeds the source environment with mock
     data.
   - **Wipe Data (Source/Target):** Purges data from environments.

**Settings**
   - Define connection strings, max threads for parallelism etc.


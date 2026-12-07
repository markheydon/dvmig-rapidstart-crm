# dvmig RapidStart CRM

**This is not the original Dataverse Migrator.** It is a public, open-source derivative maintained for one migration programme: **RapidStart CRM Dataverse to Dynamics 365 Sales and Customer Service**.

## Credit where it belongs

The migration engine is [**dvmig**](https://github.com/danielsolin/dvmig) by [**Daniel Solin**](https://github.com/danielsolin). Daniel authored the core design, `dvmig.Core`, plugins, CLI, and XrmToolBox plugin. **Mark Heydon did not create dvmig**; this repository applies Daniel's MIT-licensed work to a specific customer programme and will add RapidStart-focused configuration and behaviour over time.

| Repository | Role |
| --- | --- |
| [danielsolin/dvmig](https://github.com/danielsolin/dvmig) | Upstream general-purpose Dataverse migrator |
| [markheydon/dvmig-rapidstart-crm](https://github.com/markheydon/dvmig-rapidstart-crm) | RapidStart CRM-focused derivative (this repo) |

**Upstream base for this tree:** `danielsolin/dvmig` @ `776fbae`, plus local provider-factory test and implementation work carried in from a working copy.

See [GOALS.md](GOALS.md) for programme intent and boundaries.

## What ships here

Same major components as upstream (until the planned .NET 10 upgrade removes Windows-only pieces):

- **`dvmig.Core`**: migration and sync logic (.NET Standard 2.0 / `net48` on Windows).
- **`dvmig.Cli`**: terminal UI (.NET 9 today; .NET 10 planned).
- **`dvmig.XTB`**: XrmToolBox plugin (`net48`, scheduled for removal in the .NET 10 upgrade).
- **`dvmig.Plugins`**: Dataverse plugin for audit field preservation.
- **`dvmig.Tests`**: unit tests (xUnit v2 / Moq today).

Guides from upstream:

- [CLI guide](docs/CLI-GUIDE.md)
- [XrmToolBox guide](docs/XTB-GUIDE.md)

## Quick start

Requires the .NET SDK versions pinned in [global.json](global.json). In the [Dev Container](.devcontainer/devcontainer.json) or a local SDK install:

```bash
dotnet build dvmig.sln -c Release
dotnet test dvmig.sln -c Release --no-build
```

On Linux and in CI, use the solution filter [dvmig.linux.slnf](dvmig.linux.slnf) (excludes `dvmig.XTB` and `net48` builds). That exception goes away when the .NET 10 upgrade removes Windows-only targets.

```bash
dotnet build dvmig.linux.slnf -c Release -warnaserror
dotnet test dvmig.linux.slnf -c Release --no-build
```

## Architecture

High-level sync flow (from upstream `dvmig.Core`):

```mermaid
flowchart TD
    Start(["Start Sync Record"]) --> CheckSynced{"Already Synced?"}
    CheckSynced -- Yes --> Done(["Finish (Success)"])
    CheckSynced -- No --> Prepare["Prepare Record for Target"]
    Prepare --> AttemptSync["Attempt Create / Update on Target"]
    AttemptSync --> SyncResult{"Result?"}
    SyncResult -- Success --> MarkSynced["Mark Record as Synced"] --> Done
```

Full detail and feature list remain in upstream documentation; this README focuses on **provenance and this derivative's purpose**.

## Contributing

This repo follows Mark Heydon's C# OSS scaffold (agents, CI, conventions). Read [CONTRIBUTING.md](CONTRIBUTING.md) and [AGENTS.md](AGENTS.md) before opening a pull request.

## Licence

MIT - see [LICENSE](LICENSE). Original software copyright Daniel Solin; derivative scaffolding and RapidStart-specific changes copyright Mark Heydon as stated in the licence file.
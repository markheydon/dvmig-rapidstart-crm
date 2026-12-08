# dvmig RapidStart CRM

**This is not the original Dataverse Migrator.** It is a public, open-source derivative maintained for one migration programme: **RapidStart CRM Dataverse to Dynamics 365 Sales and Customer Service**.

## Credit where it belongs

The migration engine is [**dvmig**](https://github.com/danielsolin/dvmig) by [**Daniel Solin**](https://github.com/danielsolin/dvmig). Daniel authored the core design and original `dvmig.Core`, plugins, CLI, and XrmToolBox plugin. **Mark Heydon did not create dvmig**; this repository applies Daniel's MIT-licensed work to a specific customer programme and adds RapidStart-focused configuration and behaviour over time.

| Repository | Role |
| --- | --- |
| [danielsolin/dvmig](https://github.com/danielsolin/dvmig) | Upstream general-purpose Dataverse migrator |
| [markheydon/dvmig-rapidstart-crm](https://github.com/markheydon/dvmig-rapidstart-crm) | RapidStart CRM-focused derivative (this repo) |

**Upstream base for this tree:** `danielsolin/dvmig` @ `776fbae`, plus local provider-factory test and implementation work carried in from a working copy.

See [GOALS.md](GOALS.md) for programme intent and boundaries.

## What ships here

- **`dvmig.Core`**: migration and sync logic (**.NET 10**).
- **`dvmig.Cli`**: terminal UI (**.NET 10**).
- **`dvmig.Tests`**: unit tests (xUnit v3 / NSubstitute).

This fork does **not** ship the XrmToolBox plugin or the Dataverse audit-preservation plug-in. Target created-on and modified-on reflect Dataverse defaults after sync.

Documentation:

- [Documentation index](docs/README.md)
- [CLI guide](docs/CLI-GUIDE.md)
- [Entra certificate guide](docs/ENTRA-CERTIFICATE.md)
- [Migration runbook](docs/MIGRATION-RUNBOOK.md)

## Quick start

Requires the .NET SDK pinned in [global.json](global.json). In the [Dev Container](.devcontainer/devcontainer.json) or a local SDK install:

**Contributors** (build and test):

```bash
dotnet build dvmig.slnx -c Release -warnaserror
dotnet test dvmig.slnx -c Release --no-build
```

**Operators** (run the migration CLI after build): see the [CLI guide](docs/CLI-GUIDE.md#build-and-run). Programme environments use [Entra certificate authentication](docs/ENTRA-CERTIFICATE.md) (see [ADR-0002](adr/adr-0002-entra-certificate-auth.md)).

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
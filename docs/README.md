# Documentation

**Audience:** Operators and contributors working on the **RapidStart CRM to Dynamics 365 Sales and Customer Service** migration programme.

This folder is the home for operator-facing guides and reference material. Repository orientation, goals, and scope live in the root [README.md](../README.md), [GOALS.md](../GOALS.md), and [SCOPE.md](../SCOPE.md).

The migration engine is Daniel Solin's [**dvmig**](https://github.com/danielsolin/dvmig). This derivative is maintained by Mark Heydon for one programme; see [GOALS.md](../GOALS.md) for attribution.

## Guides

| Document | Type | Purpose |
| --- | --- | --- |
| [CLI guide](CLI-GUIDE.md) | How-to | Build, configure, and run `dvmig.Cli` on .NET 10 |
| [Entra certificate guide](ENTRA-CERTIFICATE.md) | How-to | App registration, Key Vault, and certificate auth |
| [Install DVMig components](INSTALL-DVMIG-COMPONENTS.md) | How-to | Target `dm_migrationfailure` schema before first sync (certificate Dev Container) |
| [Migration runbook](MIGRATION-RUNBOOK.md) | How-to | Repeatable programme sync workflow (high level) |
| [Account sync probe](SYNC-PROBE.md) | How-to | Debug harness for single-table account sync (overlap and skip diagnosis) |

## Related material

| Document | Audience |
| --- | --- |
| [adr/adr-0001-net10-cli-only.md](../adr/adr-0001-net10-cli-only.md) | Accepted platform decision (CLI-only, no plug-in) |
| [adr/adr-0002-entra-certificate-auth.md](../adr/adr-0002-entra-certificate-auth.md) | Accepted programme connectivity (Entra certificate, application users) |
| [plan/RELEASE.md](../plan/RELEASE.md) | Maintainer release steps |
| [SUPPORT.md](../SUPPORT.md) | Where to report issues |

## Publishing

There is no GitHub Pages site configured for this repository today. Links in these files use repository-relative paths so they work on GitHub and in local clones.
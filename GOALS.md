# Goals

**Project:** dvmig RapidStart CRM (`markheydon/dvmig-rapidstart-crm`)
**Maintainer:** Mark Heydon
**Original author (engine):** Daniel Solin ([danielsolin/dvmig](https://github.com/danielsolin/dvmig))
**Last updated:** 2026-12-08

---

## Programme migration scope

These constraints apply to the whole RapidStart programme, not only account sync.

### Environments and apps

| Role | Typical footprint |
| --- | --- |
| **Source** | RapidStart CRM on Dataverse. No full **Dynamics 365 Sales** (or equivalent product-catalog) solution footprint. |
| **Target** | Intended end-state org: RapidStart CRM **plus** **Dynamics 365 Sales** and **Customer Service** (and their solution fields). |

The source schema is usually a **subset** of the target. Sync reads attributes present on the source; target-only fields (for example Sales lookups) are not required from the source and may remain empty until set in the target apps.

### Data in scope (all migrated tables)

- Migrate only records that are **open** (active) at cutover on **non-activity** entities (for example accounts, contacts, cases, opportunities, and other party or transaction tables that use `statecode`).
- **Activities** (email, task, phone call, appointment, and other activity types) migrate **all** rows linked to in-scope parties; completed or cancelled activity state is expected and in scope.
- Treat **inactive**, **deactivated**, and other **closed historical** rows as **out of scope** on non-activity tables (for example inactive accounts, closed cases where policy excludes them).
- Operators validate party and transaction tables against **active** row counts and business views; activity tables against the activity sets tied to migrated parties.

---

## Provenance (read this first)

**Daniel Solin created Dataverse Migrator (dvmig).** This repository is a **derivative** maintained for a single programme. It must always be obvious in README, issues, and releases that:

- The core migration tool is Daniel's work, under MIT, at [github.com/danielsolin/dvmig](https://github.com/danielsolin/dvmig).
- Mark Heydon maintains this RapidStart CRM variant and did **not** claim authorship of the original engine.
- This repo is **not** a replacement for upstream and does not publish the official `dvmig.XTB` NuGet package.

---

## Why this exists

Migrate data from a **RapidStart CRM** Dataverse environment into a **new Dynamics 365 Sales and Customer Service** environment using dvmig's sync model (created-by and modified-by mapping via `CallerId`; target created-on and modified-on follow Dataverse defaults per [ADR-0001](adr/adr-0001-net10-cli-only.md)), with changes and configuration specific to that programme.

---

## Goals for v1.0

- **G1:** Stand up this public OSS repo with clear upstream attribution and programme scope.
- **G2:** Upgrade the codebase to **.NET 10**, removing `net48`, the XrmToolBox plugin, and Windows-centric publish flows where they are no longer needed.
- **G3:** Adapt dvmig configuration and behaviour for RapidStart CRM to D365 Sales and Customer Service migration (entities, mappings, runbooks), consistent with [programme migration scope](#programme-migration-scope) above.

---

## Success looks like

- Operators can run a documented, repeatable migration for the RapidStart programme using this repo.
- CI on Ubuntu builds and tests the supported surface without Windows runners.
- Upstream and derivative roles stay distinct in documentation and release artefacts.

---

## Kill criteria

- Upstream dvmig absorbs the programme requirements with maintained support, making this derivative redundant.
- The programme ends without a need to preserve this fork.

---

## What this is NOT for

(See also: [SCOPE.md](SCOPE.md))

- Claiming credit for Daniel Solin's dvmig.
- Replacing [danielsolin/dvmig](https://github.com/danielsolin/dvmig) as the general-purpose migrator.
- Publishing `dvmig.XTB` to NuGet.org under this fork.
- A generic "any Dataverse migration" product without RapidStart/programme context.

---

## Revision history

| Date | Change | Reason |
| --- | --- | --- |
| 2026-12-07 | Initial goals from csharp-oss-template | New derivative repository |
| 2026-12-07 | G2 .NET 10 CLI-only upgrade | See ADR-0001 |
| 2026-12-08 | Entra certificate connectivity documented | See ADR-0002 and `docs/ENTRA-CERTIFICATE.md` |
| 2026-12-08 | Programme migration scope (apps, active-only data) | Operator alignment after first account sync probe |
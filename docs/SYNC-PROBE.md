# Account sync probe

## Purpose

`dvmig.SyncProbe` is an operator diagnostics tool. It runs the same account sync path as **Synchronization → Sync Selected** in `dvmig.Cli`, but without Spectre.Console prompts. Use it to see whether sync would skip records (source GUIDs already on the target) before treating a green progress bar as a successful migration.

This project is not part of the programme release surface; it exists for debugging only.

## Prerequisites

- Source and target connection strings already saved via `dvmig.Cli` **Settings** (certificate or other auth supported by `ProviderFactory`).
- Same environment pairing you intend to migrate (for example RapidStart source and dev target).

## Run

```bash
dotnet run --project src/dvmig.SyncProbe -c Release
```

### Account–contact diagnostic

Compare `parentcustomerid`, connection rows, and open task regarding types:

```bash
sv run dotnet run --project src/dvmig.SyncProbe -c Release --no-build -- \
  --diagnose-relationship <accountId> <contactId>
```

The probe prints:

- WhoAmI for source and target (`OrganizationId`, `UserId`) and URLs from settings.
- Whether `dm_migrationfailure` metadata is ready on the target (log only; no install).
- Source and target account counts and paged primary-key overlap. Source account counts use the same **in-scope open** filter as account sync (`statecode` 0); activity entities are not open-filtered in the full CLI sync. Target counts are all rows.
- A warning when every source account ID already exists on the target and `ForceResync` is false (the engine will skip all accounts without creating rows).

It then asks:

```text
Start account sync? [y/n]
```

On **y**, it calls `InitializeSyncAsync` and `SyncAsync("account", …)` with the same `SyncOptions` defaults as the CLI sync workflow (`MigrateOpenRecordsOnly`, `PreserveAuditData`, `StripMissingDependencies`, parallelism and auto-create from settings).

Retrieve columns use **source** metadata intersected with **target** attributes: only fields that exist on both environments are queried from the source. Target-only solution fields (for example from D365 Sales) are not requested; source-only columns that were never published to production (for example some `fw_*` fields) are omitted from retrieve and write.

After sync it prints count deltas and a one-line summary. Detailed engine messages go to the same Serilog file as the CLI (see [CLI guide](CLI-GUIDE.md#logging)).

## Interpreting results

| Observation | Likely meaning |
| --- | --- |
| **ERROR: same OrganizationId** on source and target | Both connection strings authenticate to the **same** Dataverse org even if host names differ. Sync cannot migrate between environments until Settings URLs are corrected. |
| `Overlapping GUIDs` equals source ID count | Sync skips creates; use **Re-sync Recommended** in the CLI or wipe target data per [migration runbook](MIGRATION-RUNBOOK.md) if dev should be repopulated. |
| Overlap zero but target count unchanged after sync | Investigate Serilog (`Synced account:` lines vs errors); check application user rights on target `account`. |
| `progressOk` / `progressFail` small on a **re-run** with high overlap | Normal: only source ids **not** already on the target are attempted; overlapping ids are skipped without progress events. |
| Source aggregate 40 but in-scope open count 36 | Inactive or other non-open rows are **out of programme scope** ([GOALS.md](../GOALS.md)); they are not migrated by design. |
| `dm_migrationfailure initialized: false` | Table missing, schema incomplete, or app user cannot read entity metadata (probe continues; failure logging during sync may not work). |

## Related

- [CLI guide](CLI-GUIDE.md)
- [Migration runbook](MIGRATION-RUNBOOK.md)
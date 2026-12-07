---
title: "ADR-0001: .NET 10 CLI-only surface"
status: "Accepted"
date: "2026-12-07"
authors: "Mark Heydon (maintainer)"
tags: ["architecture", "platform", ".net"]
supersedes: ""
superseded_by: ""
---

# ADR-0001: .NET 10 CLI-only surface

## Status

**Accepted**

## Context

This derivative targets Linux-first CI and a single migration programme. The upstream tree shipped `dvmig.XTB` (XrmToolBox, `net48`), a Dataverse plug-in (`dvmig.Plugins`, `netstandard2.0`), and multi-targeted `dvmig.Core`. That split forced a Linux solution filter, dual SDK targeting packs, and Windows-centric publish settings. Programme operators will use the CLI only.

## Decision

- Target **.NET 10** (`net10.0`) for `dvmig.Core`, `dvmig.Cli`, and `dvmig.Tests` only.
- **Remove** `dvmig.XTB`, `dvmig.Plugins`, and all plug-in deployment, `dm_sourcedata` schema, and audit-preservation runtime in Dataverse.
- **Retain** `dm_migrationfailure` provisioning and sync failure logging.
- Adopt the C# OSS template **`Directory.Build.props`** (warnings as errors, `AnalysisLevel` latest-recommended) and **Central Package Management** via `Directory.Packages.props`.
- Move tests to **xUnit v3** on **Microsoft.Testing.Platform** with **NSubstitute**.

Audit timestamps on migrated records are no longer rewritten on the target; created-on and modified-on reflect Dataverse defaults.

## Consequences

### Positive

- **POS-001**: One solution (`dvmig.slnx`), one SDK line, and Ubuntu CI without a filter file.
- **POS-002**: Aligned package versions and template build policy across projects.
- **POS-003**: Modern test runner and MTP-native `dotnet test` on .NET 10.

### Negative

- **NEG-001**: Source created-on and modified-on are not preserved on the target without the removed plug-in.
- **NEG-002**: Operators cannot use XrmToolBox against this fork; they must use the CLI.
- **NEG-003**: Analyser fixes and targeted `.editorconfig` suppressions were required for legacy upstream API shapes (`Shared` namespace, `CancellationToken` parameter order).

## Alternatives Considered

### Keep plug-in on netstandard2.0

- **ALT-001**: **Description**: Retain `dvmig.Plugins` for audit preservation while upgrading CLI and Core to `net10.0`.
- **ALT-002**: **Rejection Reason**: Programme scope is CLI-only; maintaining plug-in deployment and sandbox constraints was rejected explicitly.

### Multi-target Core (`netstandard2.0` + `net10.0`)

- **ALT-003**: **Description**: Keep `netstandard2.0` for plug-in sharing.
- **ALT-004**: **Rejection Reason**: Plug-in removal removes the need for a shared legacy TFM.

## Implementation Notes

- **IMP-001**: `global.json` pins SDK `10.0.400` with `rollForward` `latestPatch` and `test.runner` `Microsoft.Testing.Platform`.
- **IMP-002**: Direct references to `System.Security.Cryptography.Pkcs`, `ProtectedData`, and `Xml` at `10.0.15` override vulnerable transitives from XrmTooling; `11.x` is reserved for a future .NET 11 move.
- **IMP-003**: `CA1716` and `CA1068` are disabled under `src/**/*.cs` to avoid breaking upstream public API names and method signatures.
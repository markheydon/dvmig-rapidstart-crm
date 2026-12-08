---
title: "ADR-0002: Entra certificate authentication for Dataverse"
status: "Accepted"
date: "2026-12-08"
authors: "Mark Heydon (maintainer)"
tags: ["architecture", "security", "connectivity"]
supersedes: ""
superseded_by: ""
---

# ADR-0002: Entra certificate authentication for Dataverse

## Status

**Accepted**

## Context

Programme operators connect **dvmig.Cli** to a RapidStart CRM **source** and a D365 Sales / Customer Service **target** on every sync. Interactive OAuth and long-lived client secrets are awkward in Linux CI, Dev Containers, and unattended rehearsals. The fork already uses `Microsoft.PowerPlatform.Dataverse.Client` with `AuthType=Certificate` recognised as a modern auth path in [`ProviderFactory`](../src/dvmig.Core/Providers/ProviderFactory.cs).

Operators need a repeatable way to provision credentials, limit blast radius on the source (read-only where possible), and inject configuration without committing secrets. [Solo Dev Vault](https://github.com/markheydon/solo-dev-vault) maps environment variable names to Azure Key Vault secret names in a committed `solo-vault.json`.

## Decision

- Use **one** single-tenant Microsoft Entra **app registration** and **one certificate** for both Dataverse environments. The same client ID and signing certificate authenticate to source and target; environment-specific **application users** and **security roles** enforce behaviour.
- **Source** application user: custom role **dvmig Source Reader** with organisation-level **Read** on entities the sync reads (`account`, `contact`, activities, `systemuser`, `savedquery`). No create, write, delete, assign, share, or **Act on Behalf of Another User**.
- **Target** application user: custom role **dvmig Target Writer** with create, read, write, append, and append-to on those business tables, read on `systemuser`, and miscellaneous privilege **Act on Behalf of Another User** (`prvActOnBehalfOfAnotherUser`) because sync sets `CallerId` on the target.
- **Schema** provisioning (`dm_migrationfailure`) remains a human admin step on the target; the application user does not require System Administrator or customization rights.
- **Documentation and CLI defaults** promote certificate connection strings and helper scripts under `scripts/entra/`. OAuth and client secret connection strings remain supported for compatibility.
- **Secrets** for local development: committed root `solo-vault.json` with vault `kv-mheydon1973-misc` and mappings from `DVMIG_*` environment variables to Key Vault secret names. Operators run `az login` then `sv run` to start the CLI.

## Consequences

### Positive

- **POS-001**: Source data exposure is bounded by Dataverse security roles, not by issuing a second Entra app.
- **POS-002**: Certificate-based server-to-server auth suits Dev Containers and Linux without a browser redirect.
- **POS-003**: Secret values stay in Key Vault; the repository commits only non-secret manifest data.

### Negative

- **NEG-001**: Operators must maintain certificate expiry, Entra app credentials, and per-environment application users.
- **NEG-002**: **Generate Sample Data** on the source will fail under the read-only source role by design.
- **NEG-003**: Linux certificate thumbprint lookup requires import into the user X509 store or an explicit PFX path; connection strings alone cannot reference a file path.

## Alternatives Considered

### Separate Entra apps for source and target

- **ALT-001**: **Description**: Two app registrations and two certificates.
- **ALT-002**: **Rejection Reason**: Does not enforce read-only source access (that is role-based). Doubles credential lifecycle work without security benefit.

### Interactive OAuth as the primary documented path

- **ALT-003**: **Description**: Keep browser OAuth as the only first-class connection method.
- **ALT-004**: **Rejection Reason**: Poor fit for programme automation and the Linux-first Dev Container workflow.

### Client secret instead of certificate

- **ALT-005**: **Description**: Entra app secret in Key Vault.
- **ALT-006**: **Rejection Reason**: Certificates align with programme preference and avoid rotating shared secrets in connection strings where thumbprint-based store auth is enough.

## Implementation Notes

- **IMP-001**: Connection helper in `dvmig.Core` builds certificate connection strings; optional `CertificatePath` or `DVMIG_CERTIFICATE_PATH` loads a PFX with optional `DVMIG_CERTIFICATE_PASSWORD` from the environment only.
- **IMP-002**: Operator how-to: [`docs/ENTRA-CERTIFICATE.md`](../docs/ENTRA-CERTIFICATE.md) and updates to CLI guide and migration runbook.
- **IMP-003**: Success: `WhoAmI` succeeds on both environments under the intended roles; source write attempts fail with security errors.

## References

- **REF-001**: [ADR-0001](adr-0001-net10-cli-only.md) (.NET 10 CLI-only surface)
- **REF-002**: [Use connection strings (Dataverse tooling)](https://learn.microsoft.com/en-us/power-apps/developer/data-platform/xrm-tooling/use-connection-strings-xrm-tooling-connect)
- **REF-003**: [Impersonate another user](https://learn.microsoft.com/en-us/power-apps/developer/data-platform/impersonate-another-user)
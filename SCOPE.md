# Scope

**Project:** dvmig RapidStart CRM
**Last updated:** 2026-12-07

---

## In scope - v1.0

- Operating and extending Daniel Solin's dvmig for **RapidStart CRM** source environments and **D365 Sales / Customer Service** targets.
- Documentation and runbooks for that migration programme.
- **.NET 10** CLI-only delivery, Linux-first CI, and removal of legacy Windows UI (`dvmig.XTB`) and the Dataverse plug-in (see [adr/adr-0001-net10-cli-only.md](adr/adr-0001-net10-cli-only.md)).
- Provider and connectivity fixes required for programme environments (for example CRM Online / Dataverse auth paths, Entra certificate application users per [adr/adr-0002-entra-certificate-auth.md](adr/adr-0002-entra-certificate-auth.md)).

---

## Out of scope

Do not implement without an explicit scope change.

- Presenting this repo as the original dvmig or implying Mark Heydon authored the engine.
- Competing with upstream NuGet packages (`dvmig.XTB`, etc.).
- Unrelated Dataverse products with no RapidStart/programme link.
- Re-introducing XrmToolBox or server-side audit-preservation plug-ins in this fork.

---

## Revision history

| Date | Change | Reason |
| --- | --- | --- |
| 2026-12-07 | Initial scope | New derivative repository |
| 2026-12-07 | .NET 10 CLI-only | G2 upgrade landed |
| 2026-12-08 | Entra certificate connectivity | ADR-0002 programme auth |
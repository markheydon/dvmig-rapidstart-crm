# Scope

**Project:** dvmig RapidStart CRM
**Last updated:** 2026-12-07

---

## In scope - v1.0

- Operating and extending Daniel Solin's dvmig for **RapidStart CRM** source environments and **D365 Sales / Customer Service** targets.
- Documentation and runbooks for that migration programme.
- .NET 10 upgrade, Linux-first CI, and removal of legacy Windows UI (`dvmig.XTB`) as part of G2 in [GOALS.md](GOALS.md).
- Provider and connectivity fixes required for programme environments (for example CRM Online / Dataverse auth paths).

---

## Out of scope

Do not implement without an explicit scope change.

- Presenting this repo as the original dvmig or implying Mark Heydon authored the engine.
- Competing with upstream NuGet packages (`dvmig.XTB`, etc.).
- Unrelated Dataverse products with no RapidStart/programme link.
- Central package management, xUnit v3, or full template test stack until the .NET 10 upgrade work lands (see [CONVENTIONS.md](CONVENTIONS.md)).

---

## Revision history

| Date | Change | Reason |
| --- | --- | --- |
| 2026-12-07 | Initial scope | New derivative repository |
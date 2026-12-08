> Coding and design conventions for this repository.

# Conventions

**Project:** dvmig RapidStart CRM
**Last updated:** 2026-12-07

When in doubt, follow this file. Significant architecture changes need an ADR.

---

## Project structure

```
src/
├── dvmig.Core/       # Migration engine (net10.0)
├── dvmig.Cli/        # Terminal UI (net10.0)
├── dvmig.SyncProbe/  # Operator diagnostics harness (net10.0); not programme release surface
└── dvmig.Tests/      # Unit tests (net10.0, xUnit v3 / MTP)

docs/                 # Operator docs (see docs/README.md)
dvmig.slnx             # Full solution
Directory.Build.props # Template build policy (warnings as errors)
Directory.Packages.props # Central package versions
```

---

## Target frameworks

| Project | TFM | Notes |
| --- | --- | --- |
| dvmig.Core | `net10.0` | |
| dvmig.Cli | `net10.0` | |
| dvmig.SyncProbe | `net10.0` | Diagnostics only |
| dvmig.Tests | `net10.0` | |

SDK: .NET 10 pinned in `global.json` (`rollForward: latestPatch`). Tests use Microsoft.Testing.Platform via `global.json` `test.runner`.

**Central package management:** enabled in `Directory.Packages.props`.

**Directory.Build.props** from the C# OSS template applies globally (nullable, implicit usings, warnings as errors, `AnalysisLevel` latest-recommended).

---

## C# style

- [`.editorconfig`](.editorconfig) from the C# OSS template (4-space indent, Allman braces, file-scoped namespaces preferred).
- Imported upstream code was reformatted to match; further edits should follow the same rules.
- Nullable reference types enabled globally via `Directory.Build.props`.

---

## Testing

- **xUnit v3** (`xunit.v3.mtp-v2`) on **Microsoft.Testing.Platform**.
- **NSubstitute** for mocks; built-in `Assert` only (no FluentAssertions, Moq, MSTest, or NUnit).
- Test project: `src/dvmig.Tests/` (`OutputType` Exe, `IsTestProject` true).

---

## CI

- Ubuntu workflows in [`.github/workflows/ci.yml`](.github/workflows/ci.yml) and [`.github/workflows/release.yml`](.github/workflows/release.yml).
- Commands use `dvmig.slnx` and the .NET 10 SDK only.

---

## Documentation

- UK English in docs and comments.
- Do not use the em dash (Unicode U+2014). Use spaced ASCII hyphen ` - ` in prose.
- Run [`scripts/verify-no-em-dash.sh`](scripts/verify-no-em-dash.sh) before large doc edits.

---

## Attribution

User-facing docs must preserve that **Daniel Solin** authored dvmig and this repo is a RapidStart CRM derivative. See [GOALS.md](GOALS.md).
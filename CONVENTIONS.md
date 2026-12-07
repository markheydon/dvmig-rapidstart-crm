> Coding and design conventions for this repository.

# Conventions

**Project:** dvmig RapidStart CRM
**Last updated:** 2026-12-07

When in doubt, follow this file. Significant architecture changes need an ADR.

---

## Project structure

```
src/
├── dvmig.Core/       # Migration engine (.NET Standard 2.0; net48 on Windows until removed)
├── dvmig.Cli/        # TUI (net9.0 today; net10 planned)
├── dvmig.XTB/        # XrmToolBox plugin (net48; removal planned in .NET 10 upgrade)
├── dvmig.Plugins/    # Dataverse plugin
└── dvmig.Tests/      # Unit tests

docs/                 # CLI and XTB guides (from upstream)
dvmig.sln             # Full solution
dvmig.linux.slnf      # Linux / CI filter (no XTB until upgrade completes)
```

---

## Target frameworks (current)

| Project | TFM | Notes |
| --- | --- | --- |
| dvmig.Core | `netstandard2.0` (+ `net48` on Windows) | `net48` drops in .NET 10 upgrade |
| dvmig.Cli | `net9.0` | Bumps to `net10.0` in upgrade task |
| dvmig.Tests | `net9.0` | Same |
| dvmig.Plugins | `netstandard2.0` | |
| dvmig.XTB | `net48` | Removed in upgrade task |

SDK: .NET 10 pinned in `global.json` for build tooling; CLI/tests still target net9 until upgraded.

**Central package management:** not enabled. Package versions live in each `.csproj` until the .NET 10 pass.

**Directory.Build.props** from the C# OSS template (global warnings-as-errors, analysis level) is **not** applied yet.

---

## C# style

- [`.editorconfig`](.editorconfig) from the C# OSS template (4-space indent, Allman braces, file-scoped namespaces preferred).
- Imported upstream code was reformatted to match; further edits should follow the same rules.
- Nullable reference types enabled where the project already enables them.

---

## Testing (current)

- **xUnit v2** with **Moq** (upstream stack).
- Test project: `src/dvmig.Tests/`.

**Planned ( .NET 10 upgrade):** xUnit v3, Microsoft.Testing.Platform, NSubstitute, template assert rules. Do not migrate test stack without that task.

---

## CI

- Ubuntu workflows in [`.github/workflows/ci.yml`](.github/workflows/ci.yml) and [`.github/workflows/release.yml`](.github/workflows/release.yml).
- Commands use `dvmig.linux.slnf` and SDK 10 + .NET 9 targeting packs until all projects target net10.
- After the .NET 10 upgrade, CI should use `dvmig.sln` only.

---

## Documentation

- UK English in docs and comments.
- Do not use the em dash (Unicode U+2014). Use spaced ASCII hyphen ` - ` in prose.
- Run [`scripts/verify-no-em-dash.sh`](scripts/verify-no-em-dash.sh) before large doc edits.

---

## Attribution

User-facing docs must preserve that **Daniel Solin** authored dvmig and this repo is a RapidStart CRM derivative. See [GOALS.md](GOALS.md).
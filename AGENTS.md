# Agent instructions

Repository-specific operating rules for AI coding agents.

## Core context

Read before non-trivial changes:

- `GOALS.md` (includes upstream attribution)
- `SCOPE.md`
- `CONVENTIONS.md`
- `adr/` - accepted decisions

## Language

UK English in documentation, comments, and user-facing text. Do not use the em dash (U+2014); see `CONVENTIONS.md`.

## Tech stack

- **SDK:** .NET 10 (pinned in `global.json`).
- **Projects:** `dvmig.Core`, `dvmig.Cli`, `dvmig.Tests` on `net10.0` only.
- **Engine:** Daniel Solin's `dvmig.Core` (do not present changes as rewriting authorship).
- **Tests:** xUnit v3 on Microsoft.Testing.Platform, NSubstitute.
- **Packages:** Central Package Management in `Directory.Packages.props`.

## Build and test

```bash
bash scripts/verify-no-em-dash.sh
dotnet format dvmig.slnx --verify-no-changes
dotnet build dvmig.slnx -c Release -warnaserror
dotnet test dvmig.slnx -c Release --no-build
```

`dvmig.Core` builds on Linux and in CI. There is no XrmToolBox plugin or Dataverse plug-in in this fork.

## Skills

### Configuration inventory

[`.cursor/settings.json`](.cursor/settings.json) enables Cursor plugin bundles for **dotnet-agent-skills**.

| Source | In this repo |
| --- | --- |
| Project skills | [`.agents/skills/`](.agents/skills/) |
| .NET plugin bundles | `dotnet`, `dotnet-blazor`, `dotnet-data`, `dotnet-msbuild`, `dotnet-nuget`, `dotnet-test`, `dotnet-test-migration`, `dotnet-upgrade` |
| `dotnet-inspect` companion | [`.agents/skills/dotnet-inspect/`](.agents/skills/dotnet-inspect/) |

### Project skills

| Skill | Use when |
| --- | --- |
| `create-architectural-decision-record` | Creating or major-updating an ADR |
| `project-documentation` | Diátaxis and project-aware docs |
| `code-review` | PR or branch review before merge |
| `implementation-guardrails` | Non-trivial implementation or refactors |
| `dotnet-inspect` | Evidence-first .NET package investigation |

### Central package management

Versions live in [`Directory.Packages.props`](Directory.Packages.props). Project files use versionless `PackageReference` items. Bump versions there unless a one-off `VersionOverride` is documented.

## Not allowed without explicit instruction

- Modify CI/CD behaviour.
- Commit secrets or API keys.
- Remove or obscure upstream attribution in `README.md` or `GOALS.md`.
- Publish NuGet packages for removed upstream components from this fork.

## Pull request workflow

Follow [plan/PULL_REQUEST_POLICY.md](plan/PULL_REQUEST_POLICY.md) and [`.github/PULL_REQUEST_TEMPLATE.md`](.github/PULL_REQUEST_TEMPLATE.md).

Before opening a PR:

```bash
bash scripts/verify-no-em-dash.sh
dotnet format dvmig.slnx --verify-no-changes
dotnet build dvmig.slnx -c Release -warnaserror
dotnet test dvmig.slnx -c Release --no-build
```

All agent-authored pull requests require human review before merge.
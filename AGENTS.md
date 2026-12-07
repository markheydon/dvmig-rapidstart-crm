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

- **SDK:** .NET 10 (pinned in `global.json`) with .NET 9 targeting pack for CLI/tests until upgraded.
- **Engine:** Daniel Solin's `dvmig.Core` (do not present changes as rewriting authorship).
- **Tests today:** xUnit v2, Moq in `src/dvmig.Tests/`.
- **Tests planned:** xUnit v3 / MTP after the .NET 10 upgrade.

## Build and test

Full tree (Windows or when `net48` / XTB still present):

```bash
dotnet build dvmig.sln -c Release
dotnet test dvmig.sln -c Release --no-build
```

Linux, Dev Container, and **CI** (until .NET 10 upgrade removes Windows targets):

```bash
bash scripts/verify-no-em-dash.sh
dotnet format dvmig.linux.slnf --verify-no-changes
dotnet build dvmig.linux.slnf -c Release -warnaserror
dotnet test dvmig.linux.slnf -c Release --no-build
```

`dvmig.linux.slnf` excludes `dvmig.XTB`. `dvmig.Core` builds `netstandard2.0` only on non-Windows OS.

## Skills

### Configuration inventory

[`.cursor/settings.json`](.cursor/settings.json) enables Cursor plugin bundles for **dotnet-agent-skills**.

| Source | In this repo |
| --- | --- |
| Project skills | [`.agents/skills/`](.agents/skills/) |
| .NET plugin bundles | `dotnet`, `dotnet-blazor`, `dotnet-test`, `dotnet-data`, `dotnet-nuget` |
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

**Not in use.** Do not add `Directory.Packages.props` or move package versions without an explicit user request tied to the .NET 10 upgrade.

Do not add or remove NuGet packages unless the user explicitly instructs that work.

## Not allowed without explicit instruction

- Modify CI/CD behaviour.
- Commit secrets or API keys.
- Remove or obscure upstream attribution in `README.md` or `GOALS.md`.
- Publish NuGet packages for `dvmig.XTB` from this fork.

## Pull request workflow

Follow [plan/PULL_REQUEST_POLICY.md](plan/PULL_REQUEST_POLICY.md) and [`.github/PULL_REQUEST_TEMPLATE.md`](.github/PULL_REQUEST_TEMPLATE.md).

Before opening a PR (use `dvmig.linux.slnf` on Linux):

```bash
bash scripts/verify-no-em-dash.sh
dotnet format dvmig.linux.slnf --verify-no-changes
dotnet build dvmig.linux.slnf -c Release -warnaserror
dotnet test dvmig.linux.slnf -c Release --no-build
```

All agent-authored pull requests require human review before merge.
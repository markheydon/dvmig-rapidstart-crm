# Contributing

Thank you for contributing to dvmig RapidStart CRM.

## Before you open a pull request

1. Read [GOALS.md](GOALS.md), [SCOPE.md](SCOPE.md), and [AGENTS.md](AGENTS.md). Operator-facing guides live under [docs/README.md](docs/README.md).
2. Run the local verification commands:

```bash
bash scripts/verify-no-em-dash.sh
dotnet format dvmig.slnx --verify-no-changes
dotnet build dvmig.slnx -c Release -warnaserror
dotnet test dvmig.slnx -c Release --no-build
```

3. Use the [pull request template](.github/PULL_REQUEST_TEMPLATE.md).

## Attribution

Preserve upstream credit to Daniel Solin in user-facing text when describing the migration engine.
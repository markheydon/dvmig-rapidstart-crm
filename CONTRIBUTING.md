# Contributing

This repository is a **derivative** of [danielsolin/dvmig](https://github.com/danielsolin/dvmig). Please keep upstream attribution visible in docs and release notes.

Read [GOALS.md](GOALS.md), [SCOPE.md](SCOPE.md), [CONVENTIONS.md](CONVENTIONS.md), and [VERSIONING.md](VERSIONING.md).

## Development

On Linux or in the Dev Container (CI parity):

```bash
bash scripts/verify-no-em-dash.sh
dotnet format dvmig.linux.slnf --verify-no-changes
dotnet build dvmig.linux.slnf -c Release -warnaserror
dotnet test dvmig.linux.slnf -c Release --no-build
```

On Windows you may use `dvmig.sln` for the full solution including `dvmig.XTB`.

For documentation-only or mixed changes, run `bash scripts/verify-no-em-dash.sh` to guard against em dashes in product-scope markdown.

## Pull requests

Follow [plan/PULL_REQUEST_POLICY.md](plan/PULL_REQUEST_POLICY.md) and [plan/LABEL_STRATEGY.md](plan/LABEL_STRATEGY.md).

By participating, you agree to [CODE_OF_CONDUCT.md](CODE_OF_CONDUCT.md).
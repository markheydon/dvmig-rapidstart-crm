# Versioning

**Project:** dvmig RapidStart CRM
**Last updated:** 2026-12-07

Tags follow semantic versioning: `vMAJOR.MINOR.PATCH` (optional prerelease suffix).

- **`dvmig.Cli`:** [MinVer](https://github.com/adamralph/minver) derives assembly version from `v*` git tags (`MinVerTagPrefix` is `v` in `src/dvmig.Cli/dvmig.Cli.csproj`).
- **`dvmig.Core`:** No MinVer package; version is not tag-driven at the library project.
- **This fork** does not publish the official `dvmig.XTB` NuGet package.

Releases are created by [`.github/workflows/release.yml`](.github/workflows/release.yml) on tag push after CI verify/build/test on `dvmig.slnx`. See [plan/RELEASE.md](plan/RELEASE.md).
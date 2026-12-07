# Release runbook

Maintainer guide for tag-based GitHub Releases. Policy: [VERSIONING.md](../VERSIONING.md).

This derivative **does not** publish `dvmig.XTB` to NuGet.org or ship upstream `win-x64` CLI zips. Upstream release workflows were removed in favour of the C# OSS template release job.

## Steps

1. Ensure `main` is green on CI (`dvmig.slnx` on Ubuntu).
2. Merge release changes.
3. Tag and push: `git tag v0.1.0 && git push origin v0.1.0`
4. Confirm [`.github/workflows/release.yml`](../.github/workflows/release.yml) and the GitHub Releases page.

Release notes should mention that builds are based on Daniel Solin's dvmig ([upstream](https://github.com/danielsolin/dvmig)) unless the tag only contains scaffold or docs.

Tagged releases set the **CLI** assembly version via MinVer on `dvmig.Cli`; see [VERSIONING.md](../VERSIONING.md). This workflow creates a GitHub Release only (no NuGet or zip artefacts). Extend this runbook if downloadable CLI binaries are added later.
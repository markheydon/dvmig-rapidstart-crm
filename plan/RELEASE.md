# Release runbook

Maintainer guide for tag-based GitHub Releases. Policy: [VERSIONING.md](../VERSIONING.md).

This derivative **does not** publish `dvmig.XTB` to NuGet.org or ship upstream `win-x64` CLI zips. Upstream release workflows were removed in favour of the C# OSS template release job.

## Steps

1. Ensure `main` is green on CI (`dvmig.linux.slnf` on Ubuntu).
2. Merge release changes.
3. Tag and push: `git tag v0.1.0 && git push origin v0.1.0`
4. Confirm [`.github/workflows/release.yml`](../.github/workflows/release.yml) and the GitHub Releases page.

Release notes should mention that builds are based on Daniel Solin's dvmig ([upstream](https://github.com/danielsolin/dvmig)) unless the tag only contains scaffold or docs.

After the .NET 10 upgrade, extend this runbook if CLI publish artefacts are added again.
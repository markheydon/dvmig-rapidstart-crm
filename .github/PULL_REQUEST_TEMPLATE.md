## Summary

Describe what changed and why.

## Type of Change

- [ ] Documentation
- [ ] Workflow or automation
- [ ] Script update
- [ ] Agent skill or Cursor rule update
- [ ] Product code (dvmig engine or RapidStart-specific behaviour)
- [ ] Other

## Checklist

- [ ] I reviewed related docs and updated them where needed
- [ ] I kept changes scoped and avoided unrelated edits
- [ ] I preserved label strategy alignment with [plan/LABEL_STRATEGY.md](plan/LABEL_STRATEGY.md)
- [ ] Upstream attribution remains clear if user-facing docs changed
- [ ] `bash scripts/verify-no-em-dash.sh` passes
- [ ] `dotnet format dvmig.linux.slnf --verify-no-changes` passes (or I ran `dotnet format` and committed the result)
- [ ] `dotnet clean` → `restore` → `build -warnaserror` → `test --no-build` passes for `dvmig.linux.slnf` (Release)
- [ ] I did not commit API keys or live environment identifiers
- [ ] PR title and labels follow [plan/PULL_REQUEST_POLICY.md](plan/PULL_REQUEST_POLICY.md)

## Related Issues

Link related issues here (e.g. Closes #123)
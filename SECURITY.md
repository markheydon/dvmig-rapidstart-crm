# Security

Report vulnerabilities for **this derivative** via [GitHub Security Advisories](https://github.com/markheydon/dvmig-rapidstart-crm/security/advisories) or a private issue request to the maintainer.

For issues in the **original dvmig engine**, consider reporting to [danielsolin/dvmig](https://github.com/danielsolin/dvmig) as well.

Do not commit secrets, connection strings, client secrets, certificate private keys, or tenant identifiers. Use Azure Key Vault with [solo-vault.json](solo-vault.json) and `sv run` for local development; keep PFX files under `.local/` (gitignored).
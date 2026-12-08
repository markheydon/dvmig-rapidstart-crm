#!/usr/bin/env bash
# Registers a single-tenant Entra app and uploads the public certificate.
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
CERT_PEM="${1:-${ROOT}/.local/entra/dvmig-entra.pem}"
DISPLAY_NAME="${DVMIG_ENTRA_APP_NAME:-dvmig RapidStart CRM}"

if [[ ! -f "${CERT_PEM}" ]]; then
  echo "Public certificate not found: ${CERT_PEM}" >&2
  echo "Run scripts/entra/new-certificate.sh first." >&2
  exit 1
fi

if ! az account show >/dev/null 2>&1; then
  echo "Run az login before this script." >&2
  exit 1
fi

APP_ID="$(az ad app create \
  --display-name "${DISPLAY_NAME}" \
  --sign-in-audience AzureADMyOrg \
  --query appId -o tsv)"

az ad sp create --id "${APP_ID}" >/dev/null

az ad app credential reset \
  --id "${APP_ID}" \
  --cert "@${CERT_PEM}" \
  --append \
  >/dev/null

echo "Application (client) ID: ${APP_ID}"
echo
echo "Add this value to Key Vault secret dvmig-entra-client-id in kv-mheydon1973-misc"
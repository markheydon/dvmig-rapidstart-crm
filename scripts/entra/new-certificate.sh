#!/usr/bin/env bash
# Creates a self-signed certificate for Entra app registration (S2S).
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
OUT_DIR="${ROOT}/.local/entra"
YEARS="${DVMIG_CERT_YEARS:-2}"
BASENAME="${DVMIG_CERT_BASENAME:-dvmig-entra}"

mkdir -p "${OUT_DIR}"

PFX="${OUT_DIR}/${BASENAME}.pfx"
PEM="${OUT_DIR}/${BASENAME}.pem"
KEY="${OUT_DIR}/${BASENAME}.key"

if [[ -f "${PFX}" ]]; then
  echo "Certificate already exists at ${PFX}. Remove it to regenerate." >&2
  exit 1
fi

openssl req -x509 -newkey rsa:2048 \
  -keyout "${KEY}" -out "${PEM}" \
  -days "$((YEARS * 365))" -nodes \
  -subj "/CN=${BASENAME}"

openssl pkcs12 -export -out "${PFX}" -inkey "${KEY}" -in "${PEM}" -passout pass:

chmod 600 "${PFX}" "${KEY}"
chmod 644 "${PEM}"

THUMBPRINT="$(openssl x509 -in "${PEM}" -noout -fingerprint -sha1 |
  sed 's/.*=//' | tr -d ':' | tr '[:lower:]' '[:upper:]')"

echo "Public PEM (upload to Entra): ${PEM}"
echo "Private PFX (keep local):     ${PFX}"
echo "Thumbprint:                   ${THUMBPRINT}"
echo
echo "Store the thumbprint in Key Vault secret dvmig-entra-cert-thumbprint"
echo "Import the PFX in the devcontainer: dotnet run --project scripts/entra/import-certificate"
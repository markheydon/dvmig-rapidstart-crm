#!/usr/bin/env bash
# Creates application users in source and target environments with programme roles.
set -euo pipefail

SOURCE_URL="${DVMIG_SOURCE_URL:-}"
TARGET_URL="${DVMIG_TARGET_URL:-}"
APP_ID="${DVMIG_CLIENT_ID:-}"
SOURCE_ROLE="${DVMIG_SOURCE_APP_ROLE:-dvmig Source Reader}"
TARGET_ROLE="${DVMIG_TARGET_APP_ROLE:-dvmig Target Writer}"
METADATA_ROLE="${DVMIG_METADATA_APP_ROLE:-Basic User}"

if [[ -z "${SOURCE_URL}" || -z "${TARGET_URL}" || -z "${APP_ID}" ]]; then
  echo "Set DVMIG_SOURCE_URL, DVMIG_TARGET_URL, and DVMIG_CLIENT_ID." >&2
  echo "In the devcontainer, wrap with: sv run bash scripts/entra/assign-application-users.sh" >&2
  exit 1
fi

if ! command -v pac >/dev/null 2>&1; then
  echo "pac CLI is not on PATH. Install Microsoft.PowerApps.CLI.Tool." >&2
  exit 1
fi

assign_one() {
  local env_url="$1"
  local role="$2"
  local label="$3"

  if ! pac admin assign-user \
    --environment "${env_url}" \
    --user "${APP_ID}" \
    --role "${role}" \
    --application-user 2>&1; then
    echo "Failed to assign ${label} application user." >&2
    echo "Create the security role '${role}' in that environment first." >&2
    exit 1
  fi
}

assign_one "${SOURCE_URL}" "${SOURCE_ROLE}" "source (programme)"
assign_one "${SOURCE_URL}" "${METADATA_ROLE}" "source (metadata)"
assign_one "${TARGET_URL}" "${TARGET_ROLE}" "target (programme)"
assign_one "${TARGET_URL}" "${METADATA_ROLE}" "target (metadata)"

echo "Application users assigned for ${APP_ID}."
echo "Roles applied per environment: programme role plus '${METADATA_ROLE}'."
echo "Re-run is safe: pac assigns one role per call; privileges are cumulative."
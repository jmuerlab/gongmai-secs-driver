#!/usr/bin/env bash
set -euo pipefail

TAG="${1:-v1.0.0}"
REPO="${GITHUB_REPO:-jmuerlab/gongmai-secs-driver}"
SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(cd "${SCRIPT_DIR}/.." && pwd)"
OUT_DIR="${2:-${REPO_ROOT}/native}"

OS="$(uname -s | tr '[:upper:]' '[:lower:]')"
ARCH="$(uname -m)"
case "${ARCH}" in
  x86_64|amd64) ARCH="amd64" ;;
  arm64|aarch64) ARCH="arm64" ;;
  *) echo "Unsupported architecture: ${ARCH}" >&2; exit 1 ;;
esac

ASSET="gongmai-secs-driver-${TAG}-${OS}-${ARCH}.tar.gz"
BASE_URL="https://github.com/${REPO}/releases/download/${TAG}"
TMP_DIR="$(mktemp -d)"
trap 'rm -rf "${TMP_DIR}"' EXIT

echo "[download] ${BASE_URL}/${ASSET}"
curl -fsSL "${BASE_URL}/${ASSET}" -o "${TMP_DIR}/${ASSET}"
curl -fsSL "${BASE_URL}/SHA256SUMS.txt" -o "${TMP_DIR}/SHA256SUMS.txt"

EXPECTED_SHA="$(awk -v name="${ASSET}" '$2 == name { print $1 }' "${TMP_DIR}/SHA256SUMS.txt")"
if [ -z "${EXPECTED_SHA}" ]; then
  echo "ERROR: ${ASSET} not found in SHA256SUMS.txt" >&2
  exit 1
fi

if command -v sha256sum >/dev/null 2>&1; then
  ACTUAL_SHA="$(sha256sum "${TMP_DIR}/${ASSET}" | awk '{ print $1 }')"
else
  ACTUAL_SHA="$(shasum -a 256 "${TMP_DIR}/${ASSET}" | awk '{ print $1 }')"
fi

if [ "${ACTUAL_SHA}" != "${EXPECTED_SHA}" ]; then
  echo "ERROR: SHA256 mismatch for ${ASSET} (expected=${EXPECTED_SHA}, actual=${ACTUAL_SHA})" >&2
  exit 1
fi
echo "[verify] SHA256 OK: ${ACTUAL_SHA}"

mkdir -p "${OUT_DIR}"
tar -xzf "${TMP_DIR}/${ASSET}" -C "${OUT_DIR}"
chmod +x "${OUT_DIR}/secsctl" 2>/dev/null || true
echo "[done] Extracted native runtime into ${OUT_DIR}:"
ls -lh "${OUT_DIR}"

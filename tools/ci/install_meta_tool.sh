#!/usr/bin/env bash
set -euo pipefail

target=$1
curl --fail --silent --show-error --location --retry 3 --output "$target" \
  'https://www.oculus.com/download_app/?id=5159709737372459&access_token=OC%7C5159709737372459%7C'
actual=$(sha256sum "$target" | cut -d' ' -f1)
if [[ -n "${EXPECTED:-}" && "$actual" != "$EXPECTED" ]]; then
  echo "::error::ovr-platform-util has SHA-256 $actual, expected $EXPECTED"
  exit 1
fi
if [[ -z "${EXPECTED:-}" ]]; then
  echo "::warning::set the OVR_PLATFORM_UTIL_SHA256 variable to $actual to pin this version"
fi
chmod +x "$target"

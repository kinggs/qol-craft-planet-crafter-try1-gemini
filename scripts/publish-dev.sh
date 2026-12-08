#!/usr/bin/env bash
set -euo pipefail

# Rolling co-op dev prerelease publisher. Run only when you intend to push a test build to GitHub.
ROOT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
LATEST_ZIP="$(ls -t "$ROOT_DIR"/dist/QolCraftPlanetCrafter-*.zip 2>/dev/null | head -n 1 || true)"

if [[ -z "$LATEST_ZIP" ]]; then
  echo "ERROR: No packaged zip found in $ROOT_DIR/dist. Run 'make package' first." >&2
  exit 1
fi

TAG="dev-latest"
if ! gh release view "$TAG" >/dev/null 2>&1; then
  gh release create "$TAG" --prerelease --title "Rolling Dev Build" --notes "Automated rolling co-op test build."
fi

gh release upload "$TAG" "$LATEST_ZIP" --clobber
echo "Uploaded $LATEST_ZIP to release '$TAG'."

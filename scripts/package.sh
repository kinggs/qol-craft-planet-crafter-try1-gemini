#!/usr/bin/env bash
set -euo pipefail

ROOT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
DIST_DIR="$ROOT_DIR/dist"
STAGE_DIR="$DIST_DIR/stage"
PLUGIN_DIR="$STAGE_DIR/QolCraftPlanetCrafter"
BUILD_DLL="$ROOT_DIR/src/QolCraftPlanetCrafter/bin/Release/QolCraftPlanetCrafter.dll"

if [[ ! -f "$BUILD_DLL" ]]; then
  echo "ERROR: Built plugin DLL not found at $BUILD_DLL. Run 'make build' first." >&2
  exit 1
fi

BASE_VERSION="$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' "$ROOT_DIR/src/QolCraftPlanetCrafter/QolCraftPlanetCrafter.csproj" | head -n 1)"
COMMIT_COUNT="$(git -C "$ROOT_DIR" rev-list --count HEAD 2>/dev/null || true)"
SHORT_SHA="$(git -C "$ROOT_DIR" rev-parse --short HEAD 2>/dev/null || true)"
BRANCH_NAME="$(git -C "$ROOT_DIR" symbolic-ref --short HEAD 2>/dev/null || echo "local")"
TIMESTAMP="$(date -u +"%Y-%m-%dT%H:%M:%SZ")"

if [[ -n "$COMMIT_COUNT" && -n "$SHORT_SHA" ]]; then
  DISPLAY_VERSION="${BASE_VERSION}+b${COMMIT_COUNT}.${SHORT_SHA}"
else
  DISPLAY_VERSION="${BASE_VERSION}+dev"
fi

ZIP_NAME="QolCraftPlanetCrafter-${DISPLAY_VERSION}.zip"
ZIP_PATH="$DIST_DIR/$ZIP_NAME"

rm -rf "$STAGE_DIR" "$ZIP_PATH"
mkdir -p "$PLUGIN_DIR"

cp "$BUILD_DLL" "$PLUGIN_DIR/QolCraftPlanetCrafter.dll"
cp "$ROOT_DIR/LICENSE" "$PLUGIN_DIR/LICENSE"
cp "$ROOT_DIR/README.md" "$PLUGIN_DIR/README.md"
cat > "$PLUGIN_DIR/version.txt" <<EOF
${DISPLAY_VERSION}
${BRANCH_NAME} @ ${SHORT_SHA:-uncommitted} (${TIMESTAMP})
EOF

python3 - "$STAGE_DIR" "$ZIP_PATH" <<'PY'
import os
import sys
import zipfile

stage_dir, zip_path = sys.argv[1], sys.argv[2]
with zipfile.ZipFile(zip_path, "w", compression=zipfile.ZIP_DEFLATED) as zf:
    for root, _, files in os.walk(stage_dir):
        for name in sorted(files):
            full_path = os.path.join(root, name)
            rel_path = os.path.relpath(full_path, stage_dir).replace(os.sep, "/")
            if "\\" in rel_path:
                raise SystemExit(f"Invalid backslash in zip entry: {rel_path}")
            zf.write(full_path, arcname=rel_path)

with zipfile.ZipFile(zip_path, "r") as zf:
    names = zf.namelist()
    for entry in names:
        if "\\" in entry:
            raise SystemExit(f"Backslash entry detected: {entry}")
        if entry.endswith(".dll") and entry != "QolCraftPlanetCrafter/QolCraftPlanetCrafter.dll":
            raise SystemExit(f"Unexpected DLL bundled in package: {entry}")
    print("Packaged entries:")
    for entry in names:
        print(f"  {entry}")
PY

echo "Created package: $ZIP_PATH"

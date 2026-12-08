#!/usr/bin/env bash
set -euo pipefail

ROOT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
GAME_DIR="${PLANET_CRAFTER_PATH:-$HOME/.local/share/Steam/steamapps/common/The Planet Crafter}"
PLUGINS_DIR="$GAME_DIR/BepInEx/plugins/QolCraftPlanetCrafter"

LATEST_ZIP="$(ls -t "$ROOT_DIR"/dist/QolCraftPlanetCrafter-*.zip 2>/dev/null | head -n 1 || true)"
if [[ -z "$LATEST_ZIP" ]]; then
  echo "ERROR: No packaged zip found in $ROOT_DIR/dist. Run 'make package' first." >&2
  exit 1
fi

if [[ ! -d "$GAME_DIR/BepInEx/core" ]]; then
  echo "ERROR: BepInEx 5 does not appear to be installed in '$GAME_DIR'." >&2
  exit 1
fi

mkdir -p "$GAME_DIR/BepInEx/plugins"
rm -rf "$PLUGINS_DIR"
unzip -o "$LATEST_ZIP" -d "$GAME_DIR/BepInEx/plugins"

BEPINEX_CFG="$GAME_DIR/BepInEx/config/BepInEx.cfg"
if [[ -f "$BEPINEX_CFG" ]] && grep -q '^HideManagerGameObject = false' "$BEPINEX_CFG"; then
  sed -i 's/^HideManagerGameObject = false/HideManagerGameObject = true/' "$BEPINEX_CFG"
  echo "Updated BepInEx.cfg: HideManagerGameObject = true (required for Planet Crafter / Unity 6)."
fi

echo "Installed package '$LATEST_ZIP' into '$PLUGINS_DIR':"
cat "$PLUGINS_DIR/version.txt"

# Development Guide

## Toolchain

- `.NET 10 SDK` (pinned via `mise.toml`: `mise install`)
- *The Planet Crafter* local Steam installation (Unity 6 / Mono)
- BepInEx 5 (`5.4.23.6` `win_x64`) extracted into the game folder

## Path Override

`src/QolCraftPlanetCrafter/QolCraftPlanetCrafter.csproj` auto-detects the default Steam path (`$HOME/.local/share/Steam/steamapps/common/The Planet Crafter` on Linux, `C:\Program Files (x86)\Steam\steamapps\common\The Planet Crafter` on Windows). Override with either:

```bash
export PLANET_CRAFTER_PATH="/path/to/The Planet Crafter"
# or
dotnet build src/QolCraftPlanetCrafter/QolCraftPlanetCrafter.csproj -p:PlanetCrafterPath="/path/to/The Planet Crafter"
```

If game or BepInEx DLLs are missing, the `ValidateGameReferences` MSBuild target fails loudly with the expected path.

## Commands

- `make verify-and-fix` — fast loop after edits: auto-format + pure-logic NUnit tests (no game DLLs required).
- `make verify` — full gate before done/PR: format check, pure-logic tests, `Release` build with `-warnaserror`, and POSIX zip package + hygiene verification.
- `make package` — creates `dist/QolCraftPlanetCrafter-<version>.zip` with POSIX `/` zip entries and verifies no game DLLs are bundled.
- `make install` — installs the latest packaged zip into `$PLANET_CRAFTER_PATH/BepInEx/plugins/QolCraftPlanetCrafter/`.
- `scripts/Install-Mod.ps1` — Windows equivalent for co-op host installs.
- `scripts/publish-dev.sh` — optional rolling `dev-latest` GitHub prerelease upload for two-machine co-op testing (run only when intentionally publishing).

## Logs, Config & Save Safety

- **BepInEx log:** `<The Planet Crafter>/BepInEx/LogOutput.log`
- **BepInEx config:** `<The Planet Crafter>/BepInEx/config/BepInEx.cfg` — must set `HideManagerGameObject = true` (Unity 6 black-screen fix; `make install` / `Install-Mod.ps1` applies this automatically when the file exists)
- **Mod config:** `<The Planet Crafter>/BepInEx/config/com.kinggs.qolcraft.planetcrafter.cfg` (enable `Diagnostics.DebugLogging = true` for `Stopwatch` timing and container/producer scan counts)
- **Local item-lock sidecar:** `<The Planet Crafter>/BepInEx/config/com.kinggs.qolcraft.planetcrafter.locks.txt` (stores `Alt+Click` locked `WorldObjectId`s outside game saves)
- **Linux/Proton save files:** `~/.local/share/Steam/steamapps/compatdata/1284190/pfx/drive_c/users/steamuser/AppData/LocalLow/MijuGames/Planet Crafter/`
  - **Safe playtesting tip:** Back up your main save and clone it (e.g., `QolTest-1.json`) before testing experimental builds. Remember to also update `"saveDisplayName":"QolTest-1"` inside the cloned JSON so the Load Game menu distinguishes it from the original save.
- **Linux/Proton Steam launch options:** `WINEDLLOVERRIDES="winhttp=n,b" %command%`

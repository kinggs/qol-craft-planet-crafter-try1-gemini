# QoL Craft — The Planet Crafter (Attempt #1 / Experimental Run — Gemini)

> [!NOTE]
> **This repository is Attempt #1 (an experimental dry run)** built with Google Antigravity (Gemini) against [`kinggs/qol-craft`](https://github.com/kinggs/qol-craft) (`27f6a8f7b1859576ae07e2787069653e80ce703e`) to stress-test the `qol-craft` engineering playbook and harvest learnings for future runs across multiple coding agents.
>
> It is **playable** (Milestone 1 Quick Deposit, solo-verified on game `v2.104` / Build `26411416`), but it is **not** the final canonical `qol-craft-planet-crafter` release — that repo name is intentionally kept free for later iterations.

A clean, co-op-first **Tier 1 Vanilla+** quality-of-life BepInEx 5 mod for *The Planet Crafter* built using the [`qol-craft`](https://github.com/kinggs/qol-craft) engineering playbook.

## Milestone 1: Quick Deposit (`STO-4` + `STO-6`)

Return from a loot run and press **`G`** (configurable) to deposit matching backpack items into accessible communal lockers within reach:

- **Strict matching:** Only deposits into player-built communal storage lockers/crates that already contain at least one of the same item. Never pollutes empty lockers, machines, shredders, growers, death crates, vehicles, or world wreck crates.
- **Smart protection:** Leaves vanilla-locked items and non-destroyable items untouched, and keeps **1 of each consumable type** (water, oxygen, food, purification — configurable) in your backpack while depositing extras.
- **Co-op hygiene (`[private]`):** Add `[private]` anywhere in a locker's in-game label to exclude it from communal Quick Deposit (zero custom save data).
- **Vanilla reach (optional line-of-sight):** Enforces host-configured max reach (default **10m**) on the current planet. Line-of-sight wall blocking defaults to **off** (matching vanilla Auto-Crafter sphere reach) and can be toggled on via `HostPolicy.RequireLineOfSight`.
- **Actionable feedback:** Reports deposited units and destination lockers via the native HUD feed, distinguishing remaining items blocked by **full lockers**, **busy lockers** (currently open by another player), or **no matching locker**.
- **Server-authoritative co-op & vanilla-peer safe:** Uses *The Planet Crafter*'s server-authoritative inventory ownership to debit backpacks and credit lockers atomically on the host, then replicates via batched native `DirtyInventoryClientRpc`. Host never sends custom messages to unmodded peers.
- **100% vanilla save compatible:** Zero custom save data. Removing the mod leaves worlds completely loadable in vanilla.

## Install & Run

### 1. Prerequisites
- *The Planet Crafter* (Steam, Unity 6 / Mono)
- **BepInEx 5** (`5.4.23.6+` `win_x64`) extracted into your *The Planet Crafter* game folder.
- **Required `BepInEx.cfg` setting (Unity 6 fix):** set `HideManagerGameObject = true` in `<The Planet Crafter>/BepInEx/config/BepInEx.cfg` (leaving it `false` causes a black-screen hang on `BootScene` → `Intro`; `make install` applies this automatically if `BepInEx.cfg` already exists).
- **Linux / Steam Proton launch option (one-time):**
  ```text
  WINEDLLOVERRIDES="winhttp=n,b" %command%
  ```

### 2. Install the Mod Package
Extract `dist/QolCraftPlanetCrafter-<version>.zip` into:
```text
<The Planet Crafter>/BepInEx/plugins/
```
You should see `<The Planet Crafter>/BepInEx/plugins/QolCraftPlanetCrafter/QolCraftPlanetCrafter.dll`.

Or, from a local build in this repo:
```bash
make install
```

### 3. Use In-Game
1. Load a solo or hosted co-op save.
2. Stand near one or more storage lockers/crates already holding items you carry (within 10m, unobstructed by walls).
3. Press **`G`** — works both in normal gameplay and while your Inventory (`Tab`) or a locker (`Container`) window is open (still blocked in Chat, locker rename, Pause, Options, and other menus).
4. Watch the native HUD notification confirm deposited count, destination lockers, and any full/busy leftovers.

### 4. Configure
Open **Options → QoL** in-game (from either the Main Menu or Pause menu) to view live **Build & Co-op Sync status** and toggle/adjust Quick Deposit settings live — or edit:
```text
<The Planet Crafter>/BepInEx/config/com.kinggs.qolcraft.planetcrafter.cfg
```
Key settings: `Hotkey` (`G`), `KeepPerConsumableKind` (`1`), `PersonalReachMeters` (`10`), `HostPolicy.MaxReachMeters` (`10`), `HostPolicy.RequireLineOfSight` (`false`), `HostPolicy.PrivateLockerTag` (`[private]`).

### 5. Remove
Delete the plugin folder:
```text
<The Planet Crafter>/BepInEx/plugins/QolCraftPlanetCrafter/
```
Your saves remain 100% vanilla-compatible.

## Run 1 Decisions & Learnings

Key rulings and technical findings discovered while building and solo-testing Attempt #1 (tracked back into [`kinggs/qol-craft#4`](https://github.com/kinggs/qol-craft/issues/4)):

- **Server-authoritative storage (Build `26411416`):** Both player backpacks and world lockers live in `InventoriesHandler._allWorldInventories` on the host, allowing single-authority atomic transfers, batched native `DirtyInventoryClientRpc`, and native busy-locker detection via `_clientInventoryWatchers`.
- **Unity 6 + BepInEx 5 black-screen fix:** Setting `HideManagerGameObject = true` in `BepInEx/config/BepInEx.cfg` is mandatory on Unity `6000.3.2f1` (otherwise GUI launches hang on a black screen during `BootScene` → `Intro`, even though `-batchmode -nographics` boots cleanly). `make install` and `Install-Mod.ps1` apply this automatically.
- **Allow `G` inside Inventory & Locker UIs:** Blanket-blocking all open UIs felt frustrating in live play; switching to an explicit allowlist (`World`, `Equipment`, `Container`) plus a focused text-input guard keeps Chat and locker renaming safe while letting items vanish live from the open backpack grid.
- **Line-of-sight off by default (`RequireLineOfSight = false`):** Strict wall raycasting felt overly restrictive in live play and was stricter than vanilla `MachineAutoCrafter` (which uses `Physics.OverlapSphereNonAlloc`). Kept as an opt-in mod setting for hosts who want strict LOS.
- **Consumable reserve for hotbar-less play:** Keeping `1` of each consumable type (`Drinkable`, `Breathable`, `Eatable`, `Purify`) in the backpack replaces "hotbar immunity" cleanly without custom save data.
- **Inspected next-milestone hooks:** Native **QoL** Options tab (`SpaceCraft.OptionsPanel.tabsButtons` / `tabsContent`) and save-safe `Alt+Click` item locking (`INV-2` via `InventoryBlock` + persistent `WorldObject.GetId()` in a local sidecar) are both clean and feasible.
- **Process catch (OSS hygiene):** Switching from a local-only repo to a public push should always trigger the `open-source-repo` skill (`Profile: direct` for experimental runs) and `~/.dotfiles/bin/oss-audit`.

## Docs

- [`docs/Scope.md`](docs/Scope.md) — Feature scope, Tier 1 boundary, and acceptance criteria
- [`docs/Development.md`](docs/Development.md) — Building, packaging, overrides, and log paths
- [`docs/Testing.md`](docs/Testing.md) — Verification matrix and current verified status
- [`docs/Research.md`](docs/Research.md) — Assembly audit, authority model, and reference mod licenses

## License

[MIT](LICENSE).

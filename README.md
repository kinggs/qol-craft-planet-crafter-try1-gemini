# QoL Craft — The Planet Crafter (Attempt #1 / Experimental Run — Gemini)

> [!NOTE]
> **This repository is Attempt #1 (an experimental dry run)** built with Google Antigravity (Gemini) against [`kinggs/qol-craft`](https://github.com/kinggs/qol-craft) (`27f6a8f7b1859576ae07e2787069653e80ce703e`) to stress-test the `qol-craft` engineering playbook and harvest learnings for future runs across multiple coding agents.
>
> It is **playable** (Milestone 1 Quick Deposit + Bidirectional Target-Stock Restock + `Alt+Click` Item Locking, solo-verified through game `v2.206`), but it is **not** the final canonical `qol-craft-planet-crafter` release — that repo name is intentionally kept free for later iterations.

A clean, co-op-first **Tier 1 Vanilla+** quality-of-life BepInEx 5 mod for *The Planet Crafter* built using the [`qol-craft`](https://github.com/kinggs/qol-craft) engineering playbook.

## Features: Bidirectional Quick Deposit, Target-Stock Restock & Item Locking

Return from a loot run and press **`G`** (configurable) to run a single atomic, server-authoritative logistics pass within reach:

- **Phase 1 — Quick Deposit (Push Extras, `STO-4`):** Deposits matching backpack items into player-built communal storage lockers that already contain the same item. Never pushes into empty lockers, output machines, shredders, growers, death crates, vehicles, or world wreck crates.
- **Phase 2 — Bidirectional Target-Stock Restock (Pull Shortfalls):** Tops up your backpack to configurable per-category targets (**Water**, **Oxygen**, **Food**, **Purify** — default `1 / 1 / 1 / 0`) from nearby communal lockers **and** safe output-only producer machines (**Water Collectors**, **Auto-Crafters**, **Extractors**, **Beehives**). Slots freed in Phase 1 are immediately usable for Phase 2 restock.
- **Quality Hierarchy:** Uses *The Planet Crafter*'s native item restore value (`GroupItem.GetGroupValue()`) so the **highest-quality consumables** (e.g., High Quality Food > Beans > Squash > Eggplant) are kept and restocked first, while lower-quality extras are deposited first. Within the same quality tier, output producers are drained before storage lockers so Water Collectors and Auto-Crafters keep running.
- **`Alt+Click` Item Locking (`INV-2`):** Hold **`Alt` + Left-Click** any backpack item to pin/lock it with a crisp gold lock badge. Locked items remain 100% usable/eatable, are never deposited, count toward consumable stock targets, and persist in a local sidecar (`BepInEx/config/...locks.txt`) with **zero custom save data**.
- **Co-op Hygiene (`[private]` / `private`, `STO-6`):** Include `[private]` or whole-word `private` anywhere in a locker label to exclude it from both Quick Deposit and Restock.
- **Base-Scale Reach (optional line-of-sight):** Default reach is **20m** (matching vanilla Auto-Crafter sphere reach) and configurable from **1m to 100m** in **Options → QoL-Craft**. Line-of-sight wall blocking defaults to **off** and can be toggled on via `HostPolicy.RequireLineOfSight`.
- **Actionable Feedback:** Reports deposited items, restocked items, full/busy lockers, and low-stock shortfalls via the native HUD feed.
- **Server-Authoritative Co-op & Vanilla-Peer Safe:** Executes deposits and restocks atomically on the host, batches native `DirtyInventoryClientRpc` once per touched inventory, and never sends custom messages to unmodded peers.
- **100% Vanilla Save Compatible:** Zero custom save data. Removing the mod leaves worlds completely loadable in vanilla.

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
2. Stand near your storage lockers / Water Collectors / Auto-Crafters (default **20m** reach, configurable up to **100m**).
3. Press **`G`** — works both in normal gameplay and while your Inventory (`Tab`) or a locker (`Container`) window is open (still blocked in Chat, locker rename, Pause, Options, and other menus).
4. Hold **`Alt` + Left-Click** any backpack item to lock/unlock it from Quick Deposit (gold lock badge).
5. Watch the native HUD notification confirm deposited count, restocked consumables, and any full/busy/low-stock status.

### 4. Configure
Open **Options → QoL-Craft** in-game (from either the Main Menu or Pause menu) to view live **Build & Co-op Sync status** and toggle/adjust reach, restock, producer pulling, and per-category consumable stock targets live — or edit:
```text
<The Planet Crafter>/BepInEx/config/com.kinggs.qolcraft.planetcrafter.cfg
```
Key settings: `Hotkey` (`G`), `PersonalReachMeters` (`20`, `1–100`), `HostPolicy.MaxReachMeters` (`20`, `1–100`), `Logistics.RestockEnabled` (`true`), `Logistics.PullFromProducers` (`true`), `TargetWaterStock` (`1`), `TargetOxygenStock` (`1`), `TargetFoodStock` (`1`), `TargetPurifyStock` (`0`), `HostPolicy.RequireLineOfSight` (`false`), `HostPolicy.PrivateLockerTag` (`[private]`).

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
- [`docs/Research.md`](docs/Research.md) — Assembly audit, authority model, and reference implementations
- [`docs/QolCraftHandoff.md`](docs/QolCraftHandoff.md) — Complete handoff package & decision tally for folding Attempt #1 learnings into `kinggs/qol-craft`

## License

[MIT](LICENSE).

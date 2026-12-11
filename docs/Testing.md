# Verification & Testing Matrix

## Verification Levels

| Level | Method | What It Proves | What It Does *Not* Prove |
|---|---|---|---|
| **Build** | `make build` (`Release`, `-warnaserror`) | Referenced Build `26411416` + BepInEx `5.4.23.6` APIs compile cleanly. | Runtime loading, Harmony attach, input, UI, co-op RTT. |
| **Pure-Logic Tests** | `make test` (linked NUnit tests, zero game DLLs) | Item conservation, 7/10 partial-fit full reporting, busy vs full vs unmatched, `[private]` exclusion, consumable reserves, host policy clamping, `ProtocolCodec` framing, simulated host + 2-guest race & retry deduplication. | Real Unity physics raycasts, InputSystem key delivery, NGO transport. |
| **Static Inspection** | Direct decompilation of `Assembly-CSharp.dll` & `Unity.Netcode.Runtime.dll` (Build `26411416`) | Verified exact signatures, server authority for backpacks & lockers, `_clientInventoryWatchers`, `DirtyInventory`, `CustomMessagingManager`, and New Input System. | Runtime side effects. |
| **Solo / Host Smoke** | Launch installed package via Steam/Proton + inspect `BepInEx/LogOutput.log` + live keypress test | Clean plugin load, Harmony attach, in-game Quick Deposit execution, HUD feedback, save/reload safety. | Guest RTT, vanilla peer coexistence, 3-player live race. |
| **Live Co-op Matrix** | Two-machine (and 3-player for contention) co-op run + logs from all peers | Real co-op sync, vanilla-peer coexistence, live busy-locker skip, live contention safety. | Unexercised configurations. |

## Co-op Verification Checklist

- [ ] **Modded Host + Modded Guest:** Guest sees `"QoL Craft co-op sync active"` (or version mismatch warning if out of date); pressing `G` deposits into communal lockers and updates both guest backpack and host lockers cleanly.
- [ ] **Modded Host + Vanilla Guest:** Zero errors/disconnects on vanilla guest; vanilla guest sees updated locker contents when opening lockers (or live if watching).
- [ ] **Vanilla Host + Modded Guest:** Modded guest gets single clear toast (`"Quick Deposit requires the host to have QoL Craft"`); local state untouched.
- [ ] **Busy-Locker Contention:** Host opens a matching locker; guest presses `G` → locker is skipped and guest sees `"Matching lockers busy: ..."`.
- [ ] **Close / Immediate Reopen & Save / Reload:** Deposit, open/close/reopen locker, save, reload in vanilla and modded → exact item counts preserved.
- [ ] **Three-Player Race & Disconnect Recovery:** Host + two guests race for the last slot; verify item conservation across all three peers and clean state after disconnect/reconnect.

## Current Verification Status

- **Date:** 2026-12-09
- **Game Build:** `v2.104` → `v2.206` (Steam App `1284190`, Unity 6 / Mono `netstandard2.1`, Linux/Proton Experimental + BepInEx `5.4.23.6` `win_x64`)
- **Confirmed:**
  - Static assembly inspection (`Assembly-CSharp.dll`, `Unity.Netcode.Runtime.dll`, including `MachineGenerator`, `MachineAutoCrafter`, `MachineGrowerVegetationHarvestable`, `MachineConvertRecipe`, `InventoryDisplayer`, `InventoryBlock`, `GroupItem`)
  - Pure-logic NUnit suite (`make test` — **32 tests passing in ~34 ms**, zero game DLLs, covering conservation, bidirectional deposit+restock, asymmetric producer pull, quality hierarchy, `Alt+Click` `ItemLockSet`, `20m` default / `100m` cap, `ProtocolCodec` v2, `InputGuard`, `SessionStatusFormatter`, and 2-guest contention race)
  - `Release` build with `-warnaserror` (`make build`)
  - Package build & POSIX zip hygiene verification (`make package`)
  - Proton boot & live solo in-game tests (Kenny, `v2.104` → `v2.206`, Arch/Omarchy + Hyprland + Proton Experimental + BepInEx `5.4.23.6`):
    - Verified `HideManagerGameObject = true` in `BepInEx.cfg` resolves the Unity 6 `BootScene` → `Intro` black-screen hang.
    - Verified pressing `G` in-world and with Inventory (`Tab`) open deposits matching backpack items into nearby lockers and reports full-locker feedback cleanly (`0.14–0.19 ms` warm execution measured in `BepInEx/LogOutput.log`).
    - Verified typing mode (Chat / locker rename) does not trigger `G`.
    - Verified consumable reserve keeps 1 of each consumable kind and deposits extras.
    - Verified **Options → QoL-Craft** tab renders real checkboxes, live slider readouts, and live `STATUS` header (`0.1.0+b7.9443248`).
    - Verified bare `private` locker exclusion (without brackets) and `RequireLineOfSight = false` around corners.
    - Verified **`0.1.0+b8.285c5b2`** on `QolTest-1`:
      - Verified **20m reach** & scrollable **Options → QoL-Craft** menu (`contentTemplate=Scroll View Game`).
      - Verified **Asymmetric Producer Pull** live: ran outside to Water Collector with 0 water → `G` restocked Water bottle (`0.69 ms`), subsequent `G` did not push Water back into the collector (`0.14 ms`), and reported `No matching lockers in reach (low stock: Oxygen x1)`.
      - Verified **`Alt+Click` lock/unlock** live: locked 1 Iron → `G` kept the locked Iron while depositing other items & restocking Oxygen (`0.39 ms`); unlocked Iron → `G` deposited it (`0.30 ms`).
      - Caught visual bug via Screenshot 1: `InventoryDisplayer.SetInventoryBlocks` calls `SetDisplay()` before `gameObject.SetActive(true)`, so Unity's frame-1 `InventoryBlock.Start()` cleared `lockedImage`. Fixed with a dedicated `QolCraftLockOverlay` (gold slot border + top-left gold padlock badge) applied in both `SetDisplay` and `Start`.
    - Verified **`0.1.0+b9.a5aa85c`** on `QolTest-1` (final Attempt #1 solo test):
      - Confirmed **gold border + top-left padlock** renders cleanly on `Alt+Click` locked items and survives save + reload.
      - Confirmed **food quality hierarchy** live: clearing food from backpack and pressing `G` pulled **Beans** (higher food value).
      - **Important sidecar-lock UX findings surfaced for `qol-craft`:**
        1. **Quit-without-saving desync:** Because locks write immediately to the local sidecar (`com.kinggs.qolcraft.planetcrafter.locks.txt`) rather than on game save, locking an item and quitting *without saving* still leaves that `WorldObjectId` locked on reload. Future runs should scope sidecar state **per save** and flush on the game's Save hook.
        2. **Instance lock vs. target-stock rule:** Locking by `WorldObjectId` naturally disappears when the item is consumed (destroyed) or moved into a chest; surviving consumption/storage requires a category/item-type target-stock rule (`STO-5`), not an instance lock (`INV-2`).
- **Pending (deferred — Attempt #1 complete for solo):**
  - Vanilla save/reload check (`DOORSTOP_DISABLE=1`)
  - Live co-op matrix (modded host + modded guest, modded host + vanilla guest, vanilla host + modded guest, busy-locker skip, and 3-player last-slot contention race — deferred until a co-op session is available)

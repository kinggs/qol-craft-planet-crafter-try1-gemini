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

- **Date:** 2026-12-08
- **Game Build:** `v2.104`, Steam Build ID `26411416` (Steam App `1284190`, Unity `6000.3.2.11106207`, Linux/Proton Experimental + BepInEx `5.4.23.6` `win_x64`)
- **Confirmed:**
  - Static assembly inspection (`Assembly-CSharp.dll`, `Unity.Netcode.Runtime.dll`)
  - Pure-logic NUnit suite (`make test` — 23 tests passing in ~26 ms, zero game DLLs, including `InputGuard` and `SessionStatusFormatter`)
  - `Release` build with `-warnaserror` (`make build`)
  - Package build & POSIX zip hygiene verification (`make package`)
  - Proton boot & live solo in-game tests (Kenny, `v2.104` / Build `26411416`, Arch/Omarchy + Hyprland + Proton Experimental + BepInEx `5.4.23.6`):
    - Verified `HideManagerGameObject = true` in `BepInEx.cfg` resolves the Unity 6 `BootScene` → `Intro` black-screen hang.
    - Verified pressing `G` in-world deposits matching backpack items into nearby lockers and reports full-locker feedback cleanly when a matching locker is full.
    - Verified pressing `G` **with Inventory (`Tab`) open** deposits cleanly and updates the open backpack grid (`0.1.0+b2.c202d17`).
    - Verified **typing mode** (Chat / locker rename) does not trigger `G`.
    - UX finding from solo play: default `RequireLineOfSight = true` felt overly restrictive compared to vanilla `MachineAutoCrafter` (which uses `Physics.OverlapSphereNonAlloc` without wall raycasts) → flipped default to `RequireLineOfSight = false`.
- **Pending (interactive / live playtests):**
  - Native **Options → QoL** tab layout, live `STATUS` build/sync header, and live toggle/slider persistence in-game
  - Solo/host checks: `[private]` locker exclusion (re-test), reach with `RequireLineOfSight = false`, consumable reserve (keep 1 per kind), `DebugLogging` scan-timing log output, and vanilla save/reload check
  - Live co-op matrix (modded host + modded guest, modded host + vanilla guest, vanilla host + modded guest, busy-locker skip, and 3-player last-slot contention race — deferred until a co-op session is available)

# Feature Scope — Milestone 1: Quick Deposit

## Classification

- **Tier:** Tier 1 — Vanilla+ Core (zero game-rule, recipe, cost, progression, or save-format changes).
- **Catalog IDs:** `STO-4` (Quick Deposit / Stack to Nearby) + `STO-6` (Per-Chest Exclusion via `[private]` label tag).

## Player Action & Expected Result

- **Action:** Press the configured Quick Deposit key (default `G`) with no UI window open while standing near accessible communal lockers.
- **Visible result:** Eligible backpack items matching an accessible communal locker move atomically into the nearest matching locker with free slots. A native HUD notification reports deposited item count and locker count, plus any leftover items blocked by full storage or temporarily busy lockers (open by another player).
- **Vanilla rules preserved:**
  - Same-planet check and vanilla interaction reach (host max default `10m`). Line-of-sight wall blocking defaults to `false` (matching vanilla `MachineAutoCrafter`'s `OverlapSphere` reach) and remains opt-in via `HostPolicy.RequireLineOfSight`.
  - Never deposits into empty lockers, machines, shredders, locked containers, death crates, vehicles, or world scene loot.
  - Protects vanilla-locked items (`GetIsLockedInInventory()`), non-destroyable items (`GetCantBeDestroyed()`), and keeps `1` of each consumable kind (`Drinkable`, `Breathable`, `Eatable`, `Purify`) by default (configurable).
  - Zero custom save data; uninstalling leaves saves 100% loadable in vanilla.

## Co-op Policy & Authority

- Host enforces feature availability (`Enabled`), eligible containers, private-tag exclusion, line-of-sight, transfer limit, and `MaxReachMeters`.
- Guest may shorten `PersonalReachMeters` and choose local `Hotkey`, `KeepPerConsumableKind`, and `ShowToastFeedback`.
- Opt-in `Hello` / `HelloAck` over NGO `CustomMessagingManager`: host never sends custom packets to unmodded peers.

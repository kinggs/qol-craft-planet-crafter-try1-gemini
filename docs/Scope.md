# Feature Scope — Attempt #1: Bidirectional Quick Deposit, Target-Stock Restock & Item Locking

## Classification

- **Tier:** Tier 1 — Vanilla+ Core (zero game-rule, recipe, cost, progression, or save-format changes; see [`docs/QolCraftHandoff.md`](QolCraftHandoff.md) for open Tier 1/Tier 2 boundary rulings on target-stock restock, producer pulls, and reach ceilings).
- **Catalog IDs:**
  - `STO-4` — Quick Deposit (Stack to Nearby communal storage)
  - `STO-5` (evolved) — Bidirectional Target-Stock Restock with Quality Hierarchy & Asymmetric Producer Pull
  - `STO-6` — Per-Chest Exclusion (`[private]` or bare whole-word `private` locker label)
  - `INV-2` — Save-Safe Backpack Item Locking (`Alt+Click` + gold border/padlock badge)

## Player Actions & Expected Results

### 1. Logistics Hotkey (default `G`)
- **Action:** Press the configured hotkey (`G`) while in-world or while your Inventory (`Tab`) or a locker (`Container`) window is open. Blocked in Chat, locker rename (`TextInput`), Pause, Options, and other modal screens, and whenever any text input field is focused.
- **Phase 1 — Quick Deposit (Push Extras):**
  - Protects vanilla-locked items (`GetIsLockedInInventory()`), indestructible items (`GetCantBeDestroyed()`), `Alt+Click` locked items, and the **highest-quality** consumables up to each category target (`Water = 1`, `Oxygen = 1`, `Food = 1`, `Purify = 0` by default).
  - Deposits remaining matching backpack items atomically into the nearest accessible `CommunalStorage` locker already holding that item.
  - Freed backpack slots become immediately available for Phase 2.
- **Phase 2 — Bidirectional Target-Stock Restock (Pull Shortfalls):**
  - If `RestockEnabled` is on and any consumable category is below target (`owned < target`), pulls missing consumables from nearby accessible `CommunalStorage` lockers and (when `PullFromProducers` is on) verified `ProducerOutput` machines (`MachineGenerator` — Water Collectors, Extractors, Beehives — and `MachineAutoCrafter`).
  - **Ranking order:** Highest `QualityScore` (`GroupItem.GetGroupValue()`) first → `ProducerOutput` before `CommunalStorage` within the same quality tier (keeps collectors/auto-crafters flowing) → nearest distance → deterministic ID tie-break.
- **Visible result:** Native HUD notification summarizes deposited items, restocked items, and any remaining items blocked by full lockers, busy lockers (open by another peer), low stock nearby, or a full backpack.

### 2. Backpack Item Locking (`Alt+Click`)
- **Action:** Hold `Alt` + Left-Click any item in your own backpack grid.
- **Visible result:** Toggles a crisp gold slot border and top-left gold padlock badge (item icon stays full brightness and 100% usable/eatable). Locked items are never deposited and count toward owned consumable stock targets. Persisted in a local mod sidecar (`BepInEx/config/com.kinggs.qolcraft.planetcrafter.locks.txt`) with **zero custom save data**.

## Vanilla Rules Preserved

- Same-planet check and host-enforced reach (default **`20m`** matching vanilla `MachineAutoCrafter`, configurable **`1m–100m`**). Line-of-sight wall blocking defaults to **`false`** and remains opt-in via `HostPolicy.RequireLineOfSight`.
- **Asymmetric safety filters:**
  - Never deposits into empty lockers or **any** machine (`ProducerOutput` machines are strictly Pull-Only).
  - Never pushes into or pulls from `MachineGrowerBase` / `MachineGrowerVegetationHarvestable` (primary inventory holds the seed; secondary holds live growing plants), `MachineConvertRecipe` (live recipe inputs), shredders (`MachineDestructInventoryIfFull`), `InventoryLockContent`, death crates, vehicles, optimizers, or world scene loot.
  - Excludes lockers labeled with `[private]` or bare whole-word `private` (case-insensitive) from both deposit and restock.
- Zero custom save data; uninstalling leaves saves 100% loadable in vanilla.

## Co-op Policy & Authority (`ProtocolVersion = 2`)

- **Host enforces:** Feature availability (`Enabled`), `AllowRestock`, `AllowProducerRestock`, eligible containers, private-tag exclusion, `RequireLineOfSight`, `MaxItemsPerTransfer`, and `MaxReachMeters`.
- **Guest chooses locally:** Shorter `PersonalReachMeters`, `Hotkey`, `RestockEnabled`, `PullFromProducers`, per-category targets (`Water`/`Oxygen`/`Food`/`Purify`), `Alt+Click` locked `WorldObjectId`s (transmitted in `QuickDepositReq`), and `ShowToastFeedback`.
- **Opt-in & vanilla-peer safe:** Client-initiated `Hello(protocolVersion, displayVersion)` → `HelloAck(protocolVersion, displayVersion, hostPolicy)` over NGO `CustomMessagingManager`. Host never sends custom packets to unmodded peers, executes Phase 1 + Phase 2 atomically on the server, and batches native `DirtyInventoryClientRpc` once per touched inventory.

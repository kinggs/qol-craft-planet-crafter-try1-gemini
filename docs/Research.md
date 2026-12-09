# Research & Assembly Audit (`The Planet Crafter`)

## Inspected Game Build

- **Steam App ID:** `1284190`
- **Game Version:** `v2.104`
- **Steam Build ID:** `26411416` (Depot `1284192`, Manifest `6367121478108035369`)
- **Runtime:** Unity `6000.3.2.11106207` / Mono (`MonoBleedingEdge`, CLR `4.0.30319.42000`), `netstandard2.1`
- **Networking:** Unity Netcode for GameObjects (`Unity.Netcode.Runtime.dll`) over SteamNetworkingSockets / PlayFab
- **Input:** Unity New Input System (`Unity.InputSystem.dll`) exclusively — zero legacy `UnityEngine.Input.GetKey*` usage in `Assembly-CSharp.dll`.

## Authority & Inventory Transfer Audit

Inspecting `SpaceCraft.InventoriesHandler`, `SpaceCraft.Inventory`, and `SpaceCraft.PlayerMainController` in Build `26411416` answered the Milestone 1 authority question directly:

1. **Single authoritative owner (Host/Server):** Every `Inventory` — including every player's backpack (`PlayerBackpack.GetInventory()`) and every constructed container (`wo.GetLinkedInventoryId()`) — lives authoritatively in `InventoriesHandler._allWorldInventories` on the server. Ownership is **not** split between guest backpack and host locker.
2. **Native atomic transfer path:** `InventoriesHandler.TransferItemServerRpc` validates both inventories and the `WorldObject`, checks `!worldObject.GetIsLockedInInventory()`, calls `toInventory.AddItem(wo)` then `fromInventory.RemoveItem(wo)`, propagates modifications, and calls `DirtyInventory(...)`.
3. **Batched replication:** Every player calls `BeginInventoryWatch(backpack)` on spawn (`PlayerMainController.InitPlayerClientRpc` / `SetupPlayer`). Calling `DirtyInventory(invId, 0uL, ignoreEditingClient: true)` once after committing a batch sends a single native `DirtyInventoryClientRpc` snapshot to every active watcher (updating the requesting guest's backpack and any open container UI).
4. **Open-container contention detection:** Opening a container (`UiWindowContainer.SetInventories`) calls `BeginInventoryWatch(container)` and closing calls `StopInventoryWatch(container)`, populating `InventoriesHandler._clientInventoryWatchers`. Any watcher `clientId != requesterClientId` identifies a container currently open by another player (skipped as busy).
5. **No item stacking:** `Inventory._worldObjectsInInventory` is a flat `List<WorldObject>` where each slot holds one item (`IsFull() => Count >= _inventorySize`).
6. **Vanilla-peer safe custom messaging:** `Unity.Netcode.CustomMessagingManager.InvokeNamedMessage` silently ignores unregistered message hashes without logging errors or disconnecting. Keeping the handshake strictly client-initiated (`Hello` → `HelloAck`) guarantees vanilla guests receive zero custom messages and modded guests on a vanilla host fail gracefully.

## Container Classification Hazards Found in Assembly Audit

Player-constructed objects with linked inventories include non-storage machines that Quick Deposit must **never** target:

- `MachineDestructInventoryIfFull` / `ActionDestroyInventory` (Shredder — destroys contents when full)
- `InventoryLockContent` (locks deposited items permanently/on timer)
- `InventoryDestroyWhenEmpty` (death crate)
- `InventoryFromScene` (world/wreck loot crates)
- `InventoryAuthorizedGroups` (growers, vegetubes, optimizers, DNA/genetics slots)
- `MachineGenerator`, `MachineGrowerBase`, `MachineConvertRecipe`, `MachineAutoCrafter`, `MachineDroneStation`, `MachineRocketBackAndForth`, `MachineOptimizer`, `MachineDisintegrator`, `WorldUnitGenerationViaInventory`, `WorldUnitMultiplierViaInventory`
- `VehicleEquipment` / `ActionTakeControl` (vehicles)
- `ActionOpenable.notAContainer` or `uiType != DataConfig.UiType.Container`

## UI & Future Milestone Hooks Inspected (Build `26411416`)

- **Vanilla range vs. line-of-sight:** `SpaceCraft.MachineGetInRange` (used by `MachineAutoCrafter`) scans nearby containers via `Physics.OverlapSphereNonAlloc` with zero wall line-of-sight blocking. Defaulting Quick Deposit to `RequireLineOfSight = false` matches vanilla storage-range ergonomics while keeping strict LOS opt-in.
- **Native in-game Options tab (`SpaceCraft.OptionsPanel`):** Exposes parallel `public List<GameObject> tabsContent` and `public List<GameObject> tabsButtons` plus `OnClickTab(int)`. Cloning an existing tab button + content panel makes a native **QoL** Options tab feasible without IMGUI overlays.
- **Save-safe item locking / favoriting (`INV-2`, `SpaceCraft.InventoryBlock` + `InventoryDisplayer`):** `InventoryBlock` already has native `lockedImage` / `lockBigIcon` UI elements, and `InventoryDisplayer.OnImageClicked` intercepts slot clicks. Because backpacks are dynamic `List<WorldObject>` (no fixed slot indices), `Alt+Click` item locking should track persistent `WorldObject.GetId()` in a local sidecar outside game saves (zero custom save data) and include locked IDs in `QuickDepositReq` for co-op.

## Asymmetric Producer Pull Audit (`MachineGenerator`, `MachineAutoCrafter`, Growers)

Inspecting machine classes in `Assembly-CSharp.dll` revealed a strict split between **output-only producers** (safe for Restock pulls, NEVER for deposit pushes) and **input/catalyst machines** (unsafe for both push and pull):

- **Safe Pull-Only (`ContainerRole.ProducerOutput`):**
  - `MachineGenerator` (`WaterCollector1/2`, Atmospheric Water Collector, Gas/Ore Extractors, Beehives): spawns finished outputs directly into its primary linked `_inventory`. Contains zero input ingredients or seeds.
  - `MachineAutoCrafter`: pulls crafting ingredients from nearby containers and writes finished crafted items directly into `_autoCrafterInventory`. Contains zero input ingredients.
- **Explicitly Excluded from BOTH Push and Pull:**
  - `MachineGrowerBase` / `MachineGrowerVegetationHarvestable` (`VegetableGrower1/2`, `Vegetube*`, `Farm`, Algae): primary linked `_inventory` holds the **seed**; secondary `_secondInventory` holds growing world plants (`growth < 100f`) whose harvest expects `OnVegetableGrabed` / `CreateNewGrowable()` to trigger replanting. Never touch primary or unharvested grower inventories.
  - `MachineConvertRecipe` (DNA Manipulator / Incubator): holds live recipe inputs in `_inventory` during conversion.
  - `MachineDisintegrator`, `MachineOptimizer`, `WorldUnitMultiplierViaInventory`, `WorldUnitGenerationViaInventory`: hold input items, fuses, or world-unit catalysts.

## Quality Hierarchy Data (`GroupItem.GetGroupValue()`)

Every consumable `GroupItem` exposes `GetUsableType()` (`Drinkable`, `Breathable`, `Eatable`, `Purify`) and `GetGroupValue()` (the exact numeric hunger/thirst/oxygen/purification restored — e.g. High Quality Food > Beans > Squash > Eggplant). Sorting backpack reserves and restock candidates by `QualityScore` descending makes quality-aware loadout maintenance 100% data-driven with zero hardcoded item tables.

## Reference Implementations (Vanilla Games & Top Community Mods)

Curated design benchmarks surveyed when designing Bidirectional Target-Stock Logistics, Asymmetric Producer Pull, Quality Hierarchy, and `Alt+Click` Item Locking (clean-room inspiration only — **zero code copied**):

| Reference | Game / Repo | License | Key Design Patterns to Study |
|---|---|---|---|
| **Factorio Personal Logistics** | *Factorio* (vanilla) | Proprietary (vanilla design benchmark) | Bidirectional `(min, max)` per-item requests + auto-trash above `max` + pull below `min`; group presets for loadouts. |
| **Terraria Favorite + Quick Stack** | *Terraria* (vanilla) | Proprietary (vanilla design benchmark) | `Alt+Click` item favorite badge (never quick-stacked, sorted, or trashed, yet still usable) + single-button Quick Stack to Nearby Chests. |
| **Grounded Hot Deposit** | *Grounded* (vanilla) | Proprietary (vanilla design benchmark) | Toggleable per-chest Hot Deposit exclusion + base-wide quick-deposit feel. |
| **Quick Stack - Store - Sort - Trash - Restock** (`QuickStackStore`) | *Valheim* — [`Goldenrevolver/QuickStackStore`](https://github.com/Goldenrevolver/QuickStackStore) | **MIT** | Unified Quick Stack + Restock + `Alt+Click` slot/item favoriting; clean separation of deposit vs. restock flows. |
| **Inventory Profiles Next** | *Minecraft* — [`blackd/Inventory-Profiles`](https://github.com/blackd/Inventory-Profiles) | **AGPL-3.0** *(copyleft — design study only, never copy code into MIT repos!)* | `Alt+Click` / `K` locked slots, automatic hotbar refill with per-slot toggles, temporary bypass modifier. |
| **The Planet Crafter Mods** | *The Planet Crafter* — [`akarnokd/ThePlanetCrafterMods`](https://github.com/akarnokd/ThePlanetCrafterMods) | **Apache-2.0** | Ecosystem awareness for *The Planet Crafter* BepInEx 5 / Unity 6 (`HideManagerGameObject = true`, storage & crafting ergonomics). |

> **License hygiene rule:** All code in `qol-craft-planet-crafter` is written clean-room from direct assembly inspection and `qol-craft` specifications under MIT. Never copy code from AGPL/GPL or unverified-license mods.

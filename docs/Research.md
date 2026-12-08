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

## Community Ecosystem & License Notes

- **`akarnokd/ThePlanetCrafterMods`** ([GitHub](https://github.com/akarnokd/ThePlanetCrafterMods)) — Popular collection of BepInEx utility mods for *The Planet Crafter* (including storage/auto-store/machine deposit mods).
  - **License:** Apache License 2.0.
  - **Boundary:** Noted strictly for ecosystem awareness during vanilla/community audit. Zero code, patterns, or assets were copied from `akarnokd/ThePlanetCrafterMods`; all source in `qol-craft-planet-crafter` is written clean-room from our direct inspection of *The Planet Crafter* Build `26411416` and the `qol-craft` architecture.

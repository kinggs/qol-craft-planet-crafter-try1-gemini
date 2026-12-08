---
name: planet-crafter-mod-development
description: "Verified, build-stamped engine and multiplayer quirks for modding The Planet Crafter (Unity/Mono, BepInEx 5, Netcode for GameObjects). Read before writing Harmony patches or container/input/networking code in this repo."
---

# The Planet Crafter — Verified Engine Quirks

All findings below were verified by direct assembly inspection and Proton boot on **game `v2.104` / Steam Build `26411416`** (Depot `1284192`, Manifest `6367121478108035369`, Unity `6000.3.2.11106207` / Mono `netstandard2.1`, BepInEx `5.4.23.6`). Re-verify after major game updates.

## Inventory & Authority

- **Server owns all inventories:** Both player backpacks (`PlayerMainController.GetPlayerBackpack().GetInventory()`) and world containers live authoritatively in `InventoriesHandler._allWorldInventories` on the host/server.
- **No stacking:** `Inventory._worldObjectsInInventory` is a flat `List<WorldObject>` (1 slot = 1 `WorldObject`). Never assume stack counts > 1.
- **Native watcher tracking:** `InventoriesHandler._clientInventoryWatchers` (`Dictionary<int, Dictionary<ulong, uint>>`) tracks active watchers per `inventoryId`. Every player watches their own backpack from spawn (`InitPlayerClientRpc` / `SetupPlayer`); opening `UiWindowContainer` adds a watcher for the right-hand container and closing removes it.
- **Batched replication:** Call private `InventoriesHandler.DirtyInventory(int inventoryId, ulong clientEditing, bool ignoreEditingClient)` with `ignoreEditingClient: true` **once** per modified inventory after a batch mutation. This sends a single native `DirtyInventoryClientRpc` snapshot to every watcher (including the requesting guest's backpack).
- **Multi-planet filtering:** Always check `WorldObject.GetPlanetHash()` against `Managers.GetManager<PlanetLoader>().GetCurrentPlanetData().GetPlanetHash()` so storage on other planets/moons is never matched.

## Container Safety Filters

Do **not** treat every `WorldObject` with `HasLinkedInventory()` as a storage locker. Explicitly exclude:
- `ActionOpenable.notAContainer == true` or `uiType != DataConfig.UiType.Container`
- `MachineDestructInventoryIfFull` / `ActionDestroyInventory` (Shredder destroys items when full!)
- `InventoryLockContent` (locks inserted items)
- `InventoryDestroyWhenEmpty` (death crate)
- `InventoryFromScene` (world/wreck loot)
- `InventoryAuthorizedGroups` / non-empty `Inventory.GetAuthorizedGroups()`
- Any `Machine*`, `WorldUnitGenerationViaInventory`, `WorldUnitMultiplierViaInventory`, `ActionTakeControl`, or `VehicleEquipment` component

## Input & UI Hygiene

- **New Input System only:** Build `26411416` uses `Unity.InputSystem` exclusively (`Keyboard.current`). Do not call legacy `UnityEngine.Input.GetKey*`.
- **Window/typing guard:** Check `Managers.GetManager<WindowsHandler>().GetHasUiOpen()` and `activePlayer.GetPlayerCanAct().GetCanMove()` before acting on world hotkeys so chat, locker renaming (`TextInput`), pause, and options never leak keystrokes.
- **Native HUD feedback:** Use `Managers.GetManager<DisplayersHandler>().GetInformationsDisplayer().AddInformation(lifeTime, text, DataConfig.UiInformationsType.OutInventory, null)` for non-intrusive native toasts.
- **Official modded flag:** `SpaceCraft.ModHelper.GetIsModded()` checks `BepInEx\plugins` natively and appends `- Modded` to the version string in `BaseHudHandler`.

## Networking (`Unity.Netcode.Runtime`)

- `NetworkManager.Singleton.CustomMessagingManager.InvokeNamedMessage` silently drops unregistered named message hashes without error or disconnect.
- Always keep custom traffic strictly opt-in from modded clients (`Hello` → `HelloAck`) so vanilla peers never receive custom messages.

## Linux / Proton

- Extract `BepInEx_win_x64` into the Steam game folder and launch with `WINEDLLOVERRIDES="winhttp=n,b" %command%`.
- Always package release zips with POSIX `/` entry paths (never `\`).

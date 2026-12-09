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

## Container Safety Filters & Asymmetric Pull Roles

Do **not** treat every `WorldObject` with `HasLinkedInventory()` as a storage locker. Classify prefabs cleanly by `Group.stableHashCode`:
- **Communal Storage (Push + Pull):** `ActionOpenable` with `!notAContainer && uiType == DataConfig.UiType.Container`, no restricted `InventoryAuthorizedGroups`, and none of the machine/hazard components below.
- **Safe Output-Only Producers (Pull-Only — NEVER push into!):**
  - `MachineGenerator` (Water Collectors `WaterCollector1/2`, Gas/Ore Extractors, Beehives) — spawns output items directly into primary `_inventory`.
  - `MachineAutoCrafter` — writes crafted output directly into `_autoCrafterInventory`.
- **Always Excluded (neither Push nor Pull):**
  - `MachineGrowerBase` / `MachineGrowerVegetationHarvestable` (Food Growers, Vegetubes, Farms) — primary `_inventory` holds the **seed**; secondary `_secondInventory` holds growing plants requiring `OnVegetableGrabed` / `CreateNewGrowable()` to regrow.
  - `MachineConvertRecipe` (DNA Manipulator / Incubator — holds active recipe inputs)
  - `MachineDestructInventoryIfFull` / `ActionDestroyInventory` (Shredder destroys items when full!)
  - `InventoryLockContent`, `InventoryDestroyWhenEmpty` (death crate), `InventoryFromScene` (world/wreck loot)
  - `MachineOptimizer`, `MachineDisintegrator`, `WorldUnitGenerationViaInventory`, `WorldUnitMultiplierViaInventory`, `ActionTakeControl`, `VehicleEquipment`

## Quality Hierarchy & `Alt+Click` Locking

- **Consumable quality:** `GroupItem.GetUsableType()` (`Drinkable`, `Breathable`, `Eatable`, `Purify`) + `GroupItem.GetGroupValue()` gives the exact numeric restore value for descending quality ranking without hardcoding item IDs.
- **Options tab template gotcha:** Unity's `TMP_Dropdown` embeds a hidden `Toggle` inside its Template/Item prefab; when cloning a toggle row from `OptionsPanel.tabsContent`, reject any `Toggle` with a `TMP_Dropdown`/`Dropdown` ancestor and prefer `GameOptionsUtility.Toggle*` rows. Slider rows contain two `TMP_Text` components (title + value) and a `UiSliderFloat` helper that must be stripped.
- **Backpack `Alt+Click` locking:** Prefix `InventoryDisplayer.OnImageClicked` (check `Keyboard.current.leftAltKey.isPressed || rightAltKey.isPressed` + `PointerEventData.InputButton.Left` + local backpack check). **Unity lifecycle trap:** `InventoryDisplayer.SetInventoryBlocks` calls `InventoryBlock.SetDisplay()` *before* `gameObject.SetActive(true)`, so Unity runs `InventoryBlock.Start()` a second time on frame 1 and calls `lockedImage.SetActive(false)`! Render lock visuals via a dedicated child overlay (e.g., gold border + corner padlock sprite, `raycastTarget = false`) applied from **both** `SetDisplay` and `Start` postfixes. Persist `WorldObject.GetId()` in a local sidecar outside game saves.

## Input & UI Hygiene

- **New Input System only:** Build `26411416` uses `Unity.InputSystem` exclusively (`Keyboard.current`). Do not call legacy `UnityEngine.Input.GetKey*`.
- **Window/typing allowlist:** `PlayerCanAct.GetCanMove()` returns `false` whenever *any* UI window is open (`_windowsHandler.GetHasUiOpen()`). To allow safe inventory shortcuts (e.g. Quick Deposit in `DataConfig.UiType.Equipment` or `DataConfig.UiType.Container`), use an explicit `UiType` allowlist (`Null`, `Equipment`, `Container`), check `GetCanMoveAfterStart()` when inside an allowed inventory UI, and guard `EventSystem.current` against focused `TMP_InputField` / `InputField` so chat, locker renaming (`TextInput`), pause, and options never leak keystrokes.
- **Native HUD feedback:** Use `Managers.GetManager<DisplayersHandler>().GetInformationsDisplayer().AddInformation(lifeTime, text, DataConfig.UiInformationsType.OutInventory, null)` for non-intrusive native toasts.
- **Native Options tab (`SpaceCraft.OptionsPanel`):** Clone a button from `tabsButtons` and panel from `tabsContent` in a Prefix on `OptionsPanel.Start()`, strip `Localizable` + `GameOptionsUtility.*` components from cloned elements so translations/vanilla bindings don't overwrite mod UI, and use Unity 6 TMP `textWrappingMode = TextWrappingModes.Normal` (not deprecated `enableWordWrapping`).
- **Official modded flag:** `SpaceCraft.ModHelper.GetIsModded()` checks `BepInEx\plugins` natively and appends `- Modded` to the version string in `BaseHudHandler`.

## Networking (`Unity.Netcode.Runtime`)

- `NetworkManager.Singleton.CustomMessagingManager.InvokeNamedMessage` silently drops unregistered named message hashes without error or disconnect.
- Always keep custom traffic strictly opt-in from modded clients (`Hello` → `HelloAck`) so vanilla peers never receive custom messages.

## BepInEx 5 & Linux / Proton

- **Mandatory Unity 6 config:** Set `HideManagerGameObject = true` in `BepInEx/config/BepInEx.cfg`. With the default `false`, Build `26411416` (Unity `6000.3.2f1`) hangs on a plain black screen during the `BootScene` → `Intro` transition (verified live on Arch/Omarchy + Proton Experimental).
- Extract `BepInEx_win_x64` (`5.4.23.6+`) into the Steam game folder and launch with `WINEDLLOVERRIDES="winhttp=n,b" %command%`.
- Always package release zips with POSIX `/` entry paths (never `\`).

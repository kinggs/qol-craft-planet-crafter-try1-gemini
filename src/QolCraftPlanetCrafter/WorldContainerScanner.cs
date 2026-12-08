using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Reflection;
using HarmonyLib;
using QolCraftPlanetCrafter.Logic;
using SpaceCraft;
using UnityEngine;

namespace QolCraftPlanetCrafter
{
    internal static class WorldContainerScanner
    {
        private static readonly FieldInfo WatchersField =
            AccessTools.Field(typeof(InventoriesHandler), "_clientInventoryWatchers");

        private static int _losLayerMask;

        public static List<BackpackItemSnapshot> SnapshotBackpack(Inventory backpack)
        {
            var result = new List<BackpackItemSnapshot>();
            if (backpack == null)
            {
                return result;
            }

            ReadOnlyCollection<WorldObject> items = backpack.GetInsideWorldObjects();
            for (int i = 0; i < items.Count; i++)
            {
                WorldObject wo = items[i];
                if (wo == null || wo.GetGroup() == null)
                {
                    continue;
                }

                Group group = wo.GetGroup();
                bool isProtected = false;
                ConsumableReserveKind consumableKind = ConsumableReserveKind.None;

                if (group is GroupItem groupItem)
                {
                    if (groupItem.GetCantBeDestroyed())
                    {
                        isProtected = true;
                    }

                    consumableKind = MapConsumableKind(groupItem.GetUsableType());
                }

                string displayName = SafeGroupName(group);
                result.Add(new BackpackItemSnapshot(
                    wo.GetId(),
                    group.stableHashCode,
                    group.GetId(),
                    displayName,
                    wo.GetIsLockedInInventory(),
                    isProtected,
                    consumableKind));
            }

            return result;
        }

        public static List<ContainerSnapshot> ScanAccessibleContainers(
            PlayerMainController player,
            ulong requesterClientId,
            float maxReachMeters,
            bool requireLineOfSight,
            string privateTag)
        {
            var results = new List<ContainerSnapshot>();
            if (player == null || WorldObjectsHandler.Instance == null || InventoriesHandler.Instance == null)
            {
                return results;
            }

            PlanetLoader planetLoader = Managers.GetManager<PlanetLoader>();
            int currentPlanetHash = planetLoader != null && planetLoader.GetCurrentPlanetData() != null
                ? planetLoader.GetCurrentPlanetData().GetPlanetHash()
                : 0;

            Vector3 playerPosition = player.transform.position;
            Vector3 eyeOrigin = playerPosition + new Vector3(0f, 1.6f, 0f);
            float maxReachSq = maxReachMeters * maxReachMeters;

            Dictionary<int, Dictionary<ulong, uint>> watchers = GetWatchersMap();
            HashSet<WorldObject> constructed = WorldObjectsHandler.Instance.GetConstructedWorldObjects();

            foreach (WorldObject wo in constructed)
            {
                if (wo == null || !wo.GetIsPlaced() || !wo.HasLinkedInventory())
                {
                    continue;
                }

                if (currentPlanetHash != 0 && wo.GetPlanetHash() != 0 && wo.GetPlanetHash() != currentPlanetHash)
                {
                    continue;
                }

                GameObject go = wo.GetGameObject();
                if (go == null || !go.activeInHierarchy)
                {
                    continue;
                }

                Vector3 targetCenter = ResolveContainerPoint(go, wo.GetPosition());
                float distSq = (targetCenter - eyeOrigin).sqrMagnitude;
                if (distSq > maxReachSq)
                {
                    // Also check distance from player root position so tall lockers near feet are not clipped.
                    float rootDistSq = (wo.GetPosition() - playerPosition).sqrMagnitude;
                    if (rootDistSq > maxReachSq)
                    {
                        continue;
                    }

                    distSq = rootDistSq;
                }

                Inventory inv = InventoriesHandler.Instance.GetInventoryById(wo.GetLinkedInventoryId());
                if (inv == null)
                {
                    continue;
                }

                if (!IsCommunalStorageContainer(wo, go, inv))
                {
                    continue;
                }

                if (requireLineOfSight && !HasClearLineOfSight(eyeOrigin, go, targetCenter))
                {
                    continue;
                }

                string label = wo.GetText() ?? string.Empty;
                bool isPrivate = ContainerFilter.IsPrivateLabel(label, privateTag);
                bool isBusyByOther = IsWatchedByAnotherClient(watchers, inv.GetId(), requesterClientId);

                ReadOnlyCollection<WorldObject> inside = inv.GetInsideWorldObjects();
                var hashes = new List<int>(inside.Count);
                for (int i = 0; i < inside.Count; i++)
                {
                    WorldObject item = inside[i];
                    if (item != null && item.GetGroup() != null)
                    {
                        hashes.Add(item.GetGroup().stableHashCode);
                    }
                }

                results.Add(new ContainerSnapshot(
                    inv.GetId(),
                    wo.GetId(),
                    label,
                    inv.GetSize(),
                    isPrivate,
                    isBusyByOther,
                    Mathf.Sqrt(distSq),
                    hashes));
            }

            return results;
        }

        private static bool IsCommunalStorageContainer(WorldObject wo, GameObject go, Inventory inv)
        {
            if (!(wo.GetGroup() is GroupConstructible))
            {
                return false;
            }

            if (inv.GetAuthorizedGroups() != null && inv.GetAuthorizedGroups().Count > 0)
            {
                return false;
            }

            ActionOpenable openable = go.GetComponentInChildren<ActionOpenable>(includeInactive: true);
            if (openable == null || openable.notAContainer || openable.uiType != DataConfig.UiType.Container)
            {
                return false;
            }

            // Strictly exclude machines, hazardous/shredder inventories, locked inventories,
            // death crates, scene loot, vehicles, and generator/multiplier slots.
            if (HasComponentInHierarchy<InventoryFromScene>(go)
                || HasComponentInHierarchy<InventoryLockContent>(go)
                || HasComponentInHierarchy<InventoryDestroyWhenEmpty>(go)
                || HasComponentInHierarchy<MachineDestructInventoryIfFull>(go)
                || HasComponentInHierarchy<ActionDestroyInventory>(go)
                || HasComponentInHierarchy<MachineGenerator>(go)
                || HasComponentInHierarchy<MachineGrowerBase>(go)
                || HasComponentInHierarchy<MachineConvertRecipe>(go)
                || HasComponentInHierarchy<MachineAutoCrafter>(go)
                || HasComponentInHierarchy<MachineDroneStation>(go)
                || HasComponentInHierarchy<MachineRocketBackAndForth>(go)
                || HasComponentInHierarchy<MachineOptimizer>(go)
                || HasComponentInHierarchy<MachineDisintegrator>(go)
                || HasComponentInHierarchy<WorldUnitGenerationViaInventory>(go)
                || HasComponentInHierarchy<WorldUnitMultiplierViaInventory>(go)
                || HasComponentInHierarchy<ActionTakeControl>(go)
                || HasComponentInHierarchy<VehicleEquipment>(go))
            {
                return false;
            }

            if (HasComponentInHierarchy<InventoryAuthorizedGroups>(go))
            {
                InventoryAuthorizedGroups auth = go.GetComponentInChildren<InventoryAuthorizedGroups>(includeInactive: true);
                if (auth != null && auth.GetAuthorizedGroups() != null && auth.GetAuthorizedGroups().Count > 0)
                {
                    return false;
                }
            }

            return true;
        }

        private static bool HasComponentInHierarchy<T>(GameObject go) where T : Component
        {
            return go.GetComponentInChildren<T>(includeInactive: true) != null;
        }

        private static Vector3 ResolveContainerPoint(GameObject go, Vector3 fallbackPosition)
        {
            Collider collider = go.GetComponentInChildren<Collider>();
            if (collider != null)
            {
                return collider.bounds.center;
            }

            return fallbackPosition + new Vector3(0f, 0.75f, 0f);
        }

        private static bool HasClearLineOfSight(Vector3 eyeOrigin, GameObject targetGo, Vector3 targetCenter)
        {
            if (_losLayerMask == 0)
            {
                _losLayerMask = ~LayerMask.GetMask(GameConfig.commonIgnoredLayers);
            }

            Vector3 delta = targetCenter - eyeOrigin;
            float distance = delta.magnitude;
            if (distance <= 0.35f)
            {
                return true;
            }

            Vector3 direction = delta / distance;
            if (!Physics.Raycast(eyeOrigin, direction, out RaycastHit hit, distance, _losLayerMask, QueryTriggerInteraction.Ignore))
            {
                return true;
            }

            if (hit.transform == null)
            {
                return true;
            }

            if (hit.transform == targetGo.transform || hit.transform.IsChildOf(targetGo.transform))
            {
                return true;
            }

            // Allow touching another adjacent locker/crate collider right along the ray if the
            // player is standing next to a row of lockers, while still blocking on walls/floors/terrain.
            if (hit.transform.GetComponentInParent<ActionOpenable>() != null)
            {
                return true;
            }

            return false;
        }

        private static Dictionary<int, Dictionary<ulong, uint>> GetWatchersMap()
        {
            if (WatchersField == null || InventoriesHandler.Instance == null)
            {
                return null;
            }

            return WatchersField.GetValue(InventoriesHandler.Instance) as Dictionary<int, Dictionary<ulong, uint>>;
        }

        private static bool IsWatchedByAnotherClient(
            Dictionary<int, Dictionary<ulong, uint>> watchers,
            int inventoryId,
            ulong requesterClientId)
        {
            if (watchers == null || !watchers.TryGetValue(inventoryId, out Dictionary<ulong, uint> clients))
            {
                return false;
            }

            foreach (KeyValuePair<ulong, uint> entry in clients)
            {
                if (entry.Key != requesterClientId && entry.Value > 0)
                {
                    return true;
                }
            }

            return false;
        }

        private static ConsumableReserveKind MapConsumableKind(DataConfig.UsableType usableType)
        {
            switch (usableType)
            {
                case DataConfig.UsableType.Drinkable:
                    return ConsumableReserveKind.Drinkable;
                case DataConfig.UsableType.Breathable:
                    return ConsumableReserveKind.Breathable;
                case DataConfig.UsableType.Eatable:
                    return ConsumableReserveKind.Eatable;
                case DataConfig.UsableType.Purify:
                    return ConsumableReserveKind.Purify;
                default:
                    return ConsumableReserveKind.None;
            }
        }

        private static string SafeGroupName(Group group)
        {
            try
            {
                return Readable.GetGroupName(group);
            }
            catch (Exception)
            {
                return group.GetId();
            }
        }
    }
}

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
    internal readonly struct ContainerScanStats
    {
        public int ConstructedTotal { get; }
        public int InRangeCandidates { get; }
        public int EligibleNonEmpty { get; }

        public ContainerScanStats(int constructedTotal, int inRangeCandidates, int eligibleNonEmpty)
        {
            ConstructedTotal = constructedTotal;
            InRangeCandidates = inRangeCandidates;
            EligibleNonEmpty = eligibleNonEmpty;
        }
    }

    internal static class WorldContainerScanner
    {
        private const float ColliderBoundsMarginMeters = 3.0f;

        private static readonly FieldInfo WatchersField =
            AccessTools.Field(typeof(InventoriesHandler), "_clientInventoryWatchers");

        // Prefab-level storage eligibility is invariant per Group.stableHashCode.
        // Caching avoids 19 Unity GetComponentInChildren hierarchy walks per container on every deposit.
        private static readonly Dictionary<int, bool> PrefabStorageEligibilityCache = new Dictionary<int, bool>();

        private static InventoriesHandler _cachedWatchersOwner;
        private static Dictionary<int, Dictionary<ulong, uint>> _cachedWatchersMap;
        private static int _losLayerMask;

        public static void ClearCaches()
        {
            PrefabStorageEligibilityCache.Clear();
            _cachedWatchersOwner = null;
            _cachedWatchersMap = null;
        }

        public static List<BackpackItemSnapshot> SnapshotBackpack(Inventory backpack)
        {
            if (backpack == null)
            {
                return new List<BackpackItemSnapshot>(0);
            }

            ReadOnlyCollection<WorldObject> items = backpack.GetInsideWorldObjects();
            var result = new List<BackpackItemSnapshot>(items.Count);
            var groupNameCache = new Dictionary<int, string>(items.Count);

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

                int hash = group.stableHashCode;
                if (!groupNameCache.TryGetValue(hash, out string displayName))
                {
                    displayName = SafeGroupName(group);
                    groupNameCache[hash] = displayName;
                }

                result.Add(new BackpackItemSnapshot(
                    wo.GetId(),
                    hash,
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
            string privateTag,
            out ContainerScanStats stats)
        {
            var results = new List<ContainerSnapshot>(16);
            if (player == null || WorldObjectsHandler.Instance == null || InventoriesHandler.Instance == null)
            {
                stats = default;
                return results;
            }

            PlanetLoader planetLoader = Managers.GetManager<PlanetLoader>();
            int currentPlanetHash = planetLoader != null && planetLoader.GetCurrentPlanetData() != null
                ? planetLoader.GetCurrentPlanetData().GetPlanetHash()
                : 0;

            Vector3 playerPosition = player.transform.position;
            Vector3 eyeOrigin = playerPosition + new Vector3(0f, 1.6f, 0f);
            float maxReachSq = maxReachMeters * maxReachMeters;
            float preCullReach = maxReachMeters + ColliderBoundsMarginMeters;
            float preCullReachSq = preCullReach * preCullReach;

            Dictionary<int, Dictionary<ulong, uint>> watchers = GetWatchersMap();
            HashSet<WorldObject> constructed = WorldObjectsHandler.Instance.GetConstructedWorldObjects();
            int constructedTotal = constructed.Count;
            int inRangeCandidates = 0;

            foreach (WorldObject wo in constructed)
            {
                if (wo == null || !wo.HasLinkedInventory() || !wo.GetIsPlaced())
                {
                    continue;
                }

                if (currentPlanetHash != 0 && wo.GetPlanetHash() != 0 && wo.GetPlanetHash() != currentPlanetHash)
                {
                    continue;
                }

                // Fast struct-only distance pre-cull before touching any Unity GameObject or Collider.
                Vector3 woPos = wo.GetPosition();
                float rootDistSq = (woPos - playerPosition).sqrMagnitude;
                if (rootDistSq > preCullReachSq)
                {
                    continue;
                }

                inRangeCandidates++;

                Inventory inv = InventoriesHandler.Instance.GetInventoryById(wo.GetLinkedInventoryId());
                if (inv == null || inv.IsEmpty())
                {
                    // Quick Deposit only stacks into lockers already holding a matching item;
                    // empty lockers can never match and do not need snapshots or raycasts.
                    continue;
                }

                if (inv.GetAuthorizedGroups() != null && inv.GetAuthorizedGroups().Count > 0)
                {
                    continue;
                }

                GameObject go = wo.GetGameObject();
                if (go == null || !go.activeInHierarchy)
                {
                    continue;
                }

                if (!IsCommunalStoragePrefab(wo, go))
                {
                    continue;
                }

                float distSq = rootDistSq;
                Vector3 targetCenter = default;
                bool hasTargetCenter = false;

                // Only query Collider bounds if strict LOS is requested or the object sits in the
                // [maxReach, maxReach + margin] boundary shell.
                if (requireLineOfSight || rootDistSq > maxReachSq)
                {
                    targetCenter = ResolveContainerPoint(go, woPos);
                    hasTargetCenter = true;
                    float eyeDistSq = (targetCenter - eyeOrigin).sqrMagnitude;
                    if (eyeDistSq <= maxReachSq)
                    {
                        distSq = eyeDistSq;
                    }
                    else if (rootDistSq > maxReachSq)
                    {
                        continue;
                    }
                }

                if (requireLineOfSight)
                {
                    if (!hasTargetCenter)
                    {
                        targetCenter = ResolveContainerPoint(go, woPos);
                    }

                    if (!HasClearLineOfSight(eyeOrigin, go, targetCenter))
                    {
                        continue;
                    }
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

            stats = new ContainerScanStats(constructedTotal, inRangeCandidates, results.Count);
            return results;
        }

        private static bool IsCommunalStoragePrefab(WorldObject wo, GameObject go)
        {
            Group group = wo.GetGroup();
            if (!(group is GroupConstructible))
            {
                return false;
            }

            int groupHash = group.stableHashCode;
            if (PrefabStorageEligibilityCache.TryGetValue(groupHash, out bool cached))
            {
                return cached;
            }

            bool eligible = InspectPrefabStorageEligibility(go);
            PrefabStorageEligibilityCache[groupHash] = eligible;
            return eligible;
        }

        private static bool InspectPrefabStorageEligibility(GameObject go)
        {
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

            InventoryAuthorizedGroups auth = go.GetComponentInChildren<InventoryAuthorizedGroups>(includeInactive: true);
            if (auth != null && auth.GetAuthorizedGroups() != null && auth.GetAuthorizedGroups().Count > 0)
            {
                return false;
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
            InventoriesHandler instance = InventoriesHandler.Instance;
            if (WatchersField == null || instance == null)
            {
                return null;
            }

            if (ReferenceEquals(_cachedWatchersOwner, instance) && _cachedWatchersMap != null)
            {
                return _cachedWatchersMap;
            }

            _cachedWatchersOwner = instance;
            _cachedWatchersMap = WatchersField.GetValue(instance) as Dictionary<int, Dictionary<ulong, uint>>;
            return _cachedWatchersMap;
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

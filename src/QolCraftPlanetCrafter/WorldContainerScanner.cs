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
        public int EligibleStorageCount { get; }
        public int EligibleProducerCount { get; }

        public ContainerScanStats(
            int constructedTotal,
            int inRangeCandidates,
            int eligibleStorageCount,
            int eligibleProducerCount)
        {
            ConstructedTotal = constructedTotal;
            InRangeCandidates = inRangeCandidates;
            EligibleStorageCount = eligibleStorageCount;
            EligibleProducerCount = eligibleProducerCount;
        }
    }

    internal static class WorldContainerScanner
    {
        private enum PrefabScanClass
        {
            Excluded = 0,
            CommunalStorage = 1,
            ProducerOutput = 2
        }

        private const float ColliderBoundsMarginMeters = 3.0f;

        private static readonly FieldInfo WatchersField =
            AccessTools.Field(typeof(InventoriesHandler), "_clientInventoryWatchers");

        // Prefab-level classification is invariant per Group.stableHashCode.
        // Caching avoids repeated Unity GetComponentInChildren hierarchy walks on every trigger.
        private static readonly Dictionary<int, PrefabScanClass> PrefabClassCache = new Dictionary<int, PrefabScanClass>();

        private static InventoriesHandler _cachedWatchersOwner;
        private static Dictionary<int, Dictionary<ulong, uint>> _cachedWatchersMap;
        private static int _losLayerMask;

        public static void ClearCaches()
        {
            PrefabClassCache.Clear();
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
                int qualityScore = 0;

                if (group is GroupItem groupItem)
                {
                    if (groupItem.GetCantBeDestroyed())
                    {
                        isProtected = true;
                    }

                    consumableKind = MapConsumableKind(groupItem.GetUsableType());
                    if (consumableKind != ConsumableReserveKind.None)
                    {
                        qualityScore = groupItem.GetGroupValue();
                    }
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
                    consumableKind,
                    qualityScore));
            }

            return result;
        }

        public static List<ContainerSnapshot> ScanAccessibleContainers(
            PlayerMainController player,
            ulong requesterClientId,
            float maxReachMeters,
            bool requireLineOfSight,
            string privateTag,
            bool includeProducersForRestock,
            bool captureConsumableItemsForRestock,
            out ContainerScanStats stats)
        {
            var results = new List<ContainerSnapshot>(24);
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
            var groupNameCache = captureConsumableItemsForRestock ? new Dictionary<int, string>(16) : null;

            int constructedTotal = constructed.Count;
            int inRangeCandidates = 0;
            int eligibleStorageCount = 0;
            int eligibleProducerCount = 0;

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
                    // Empty lockers can neither match Quick Deposit nor supply Restock.
                    continue;
                }

                GameObject go = wo.GetGameObject();
                if (go == null || !go.activeInHierarchy)
                {
                    continue;
                }

                PrefabScanClass scanClass = ClassifyPrefab(wo, go);
                if (scanClass == PrefabScanClass.Excluded)
                {
                    continue;
                }

                if (scanClass == PrefabScanClass.ProducerOutput && !includeProducersForRestock)
                {
                    continue;
                }

                if (scanClass == PrefabScanClass.CommunalStorage
                    && inv.GetAuthorizedGroups() != null
                    && inv.GetAuthorizedGroups().Count > 0)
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
                List<int> hashes = scanClass == PrefabScanClass.CommunalStorage
                    ? new List<int>(inside.Count)
                    : null;
                List<ContainerItemSnapshot> pullableItems = null;

                for (int i = 0; i < inside.Count; i++)
                {
                    WorldObject item = inside[i];
                    if (item == null || item.GetGroup() == null)
                    {
                        continue;
                    }

                    Group group = item.GetGroup();
                    int hash = group.stableHashCode;
                    hashes?.Add(hash);

                    if (captureConsumableItemsForRestock && group is GroupItem groupItem)
                    {
                        ConsumableReserveKind kind = MapConsumableKind(groupItem.GetUsableType());
                        if (kind != ConsumableReserveKind.None)
                        {
                            if (!groupNameCache.TryGetValue(hash, out string displayName))
                            {
                                displayName = SafeGroupName(group);
                                groupNameCache[hash] = displayName;
                            }

                            if (pullableItems == null)
                            {
                                pullableItems = new List<ContainerItemSnapshot>(4);
                            }

                            pullableItems.Add(new ContainerItemSnapshot(
                                item.GetId(),
                                hash,
                                displayName,
                                item.GetIsLockedInInventory(),
                                kind,
                                groupItem.GetGroupValue()));
                        }
                    }
                }

                // Skip ProducerOutput machines that contain no pullable consumables (e.g., Ore Extractors holding Iron).
                if (scanClass == PrefabScanClass.ProducerOutput && (pullableItems == null || pullableItems.Count == 0))
                {
                    continue;
                }

                ContainerRole role = scanClass == PrefabScanClass.ProducerOutput
                    ? ContainerRole.ProducerOutput
                    : ContainerRole.CommunalStorage;

                if (role == ContainerRole.ProducerOutput)
                {
                    eligibleProducerCount++;
                }
                else
                {
                    eligibleStorageCount++;
                }

                results.Add(new ContainerSnapshot(
                    inv.GetId(),
                    wo.GetId(),
                    label,
                    inv.GetSize(),
                    isPrivate,
                    isBusyByOther,
                    Mathf.Sqrt(distSq),
                    hashes,
                    role,
                    pullableItems));
            }

            stats = new ContainerScanStats(constructedTotal, inRangeCandidates, eligibleStorageCount, eligibleProducerCount);
            return results;
        }

        private static PrefabScanClass ClassifyPrefab(WorldObject wo, GameObject go)
        {
            Group group = wo.GetGroup();
            if (!(group is GroupConstructible))
            {
                return PrefabScanClass.Excluded;
            }

            int groupHash = group.stableHashCode;
            if (PrefabClassCache.TryGetValue(groupHash, out PrefabScanClass cached))
            {
                return cached;
            }

            PrefabScanClass classified = InspectPrefabClass(go);
            PrefabClassCache[groupHash] = classified;
            return classified;
        }

        private static PrefabScanClass InspectPrefabClass(GameObject go)
        {
            // Strictly exclude hazardous/shredder inventories, locked inventories, death crates,
            // scene loot, vehicles, growers (primary inventory holds the seed!), converters
            // (holds active recipe ingredients), and optimizer/multiplier slots (holds fuses).
            if (HasComponentInHierarchy<InventoryFromScene>(go)
                || HasComponentInHierarchy<InventoryLockContent>(go)
                || HasComponentInHierarchy<InventoryDestroyWhenEmpty>(go)
                || HasComponentInHierarchy<MachineDestructInventoryIfFull>(go)
                || HasComponentInHierarchy<ActionDestroyInventory>(go)
                || HasComponentInHierarchy<MachineGrowerBase>(go)
                || HasComponentInHierarchy<MachineConvertRecipe>(go)
                || HasComponentInHierarchy<MachineDroneStation>(go)
                || HasComponentInHierarchy<MachineRocketBackAndForth>(go)
                || HasComponentInHierarchy<MachineOptimizer>(go)
                || HasComponentInHierarchy<MachineDisintegrator>(go)
                || HasComponentInHierarchy<WorldUnitGenerationViaInventory>(go)
                || HasComponentInHierarchy<WorldUnitMultiplierViaInventory>(go)
                || HasComponentInHierarchy<ActionTakeControl>(go)
                || HasComponentInHierarchy<VehicleEquipment>(go))
            {
                return PrefabScanClass.Excluded;
            }

            // Verified output-only producer machines:
            // - MachineGenerator (Water Collectors, Atmospheric Water Collector, Gas/Ore Extractors, Beehives)
            // - MachineAutoCrafter (Auto-Crafter output buffer)
            // Never push into these; safe for Restock pulls!
            if (HasComponentInHierarchy<MachineGenerator>(go)
                || HasComponentInHierarchy<MachineAutoCrafter>(go))
            {
                return PrefabScanClass.ProducerOutput;
            }

            ActionOpenable openable = go.GetComponentInChildren<ActionOpenable>(includeInactive: true);
            if (openable == null || openable.notAContainer || openable.uiType != DataConfig.UiType.Container)
            {
                return PrefabScanClass.Excluded;
            }

            InventoryAuthorizedGroups auth = go.GetComponentInChildren<InventoryAuthorizedGroups>(includeInactive: true);
            if (auth != null && auth.GetAuthorizedGroups() != null && auth.GetAuthorizedGroups().Count > 0)
            {
                return PrefabScanClass.Excluded;
            }

            return PrefabScanClass.CommunalStorage;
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

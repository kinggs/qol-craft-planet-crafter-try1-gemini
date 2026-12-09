using System;
using System.Collections.Generic;
using System.Linq;

namespace QolCraftPlanetCrafter.Logic
{
    public static class DepositPlanner
    {
        public static float ResolveEffectiveReach(QuickDepositPolicy hostPolicy, float clientRequestedReach)
        {
            if (hostPolicy == null)
            {
                throw new ArgumentNullException(nameof(hostPolicy));
            }

            float clampedHost = QuickDepositPolicy.ClampReach(hostPolicy.MaxReachMeters);
            if (float.IsNaN(clientRequestedReach) || float.IsInfinity(clientRequestedReach) || clientRequestedReach <= 0f)
            {
                return clampedHost;
            }

            float clampedClient = QuickDepositPolicy.ClampReach(clientRequestedReach);
            return Math.Min(clampedHost, clampedClient);
        }

        public static int ResolveKeepPerConsumableKind(QuickDepositPolicy hostPolicy, int? clientRequestedKeep)
        {
            if (hostPolicy == null)
            {
                throw new ArgumentNullException(nameof(hostPolicy));
            }

            if (!clientRequestedKeep.HasValue)
            {
                return QuickDepositPolicy.ClampKeepCount(hostPolicy.DefaultKeepPerConsumableKind);
            }

            return QuickDepositPolicy.ClampKeepCount(clientRequestedKeep.Value);
        }

        public static DepositPlanResult Plan(
            IReadOnlyList<BackpackItemSnapshot> backpackItems,
            IReadOnlyList<ContainerSnapshot> nearbyContainers,
            QuickDepositPolicy hostPolicy,
            QuickDepositRequestOptions requestOptions = null)
        {
            if (hostPolicy == null)
            {
                throw new ArgumentNullException(nameof(hostPolicy));
            }

            IReadOnlyList<BackpackItemSnapshot> items = backpackItems ?? Array.Empty<BackpackItemSnapshot>();
            IReadOnlyList<ContainerSnapshot> containers = nearbyContainers ?? Array.Empty<ContainerSnapshot>();

            if (!hostPolicy.Enabled || items.Count == 0)
            {
                return new DepositPlanResult(
                    Array.Empty<PlannedTransfer>(),
                    0,
                    Array.Empty<ItemBlockCount>(),
                    Array.Empty<ItemBlockCount>(),
                    0,
                    items.Count,
                    0);
            }

            float effectiveReach = ResolveEffectiveReach(
                hostPolicy,
                requestOptions != null ? requestOptions.RequestedReachMeters : hostPolicy.MaxReachMeters);
            int keepPerConsumable = ResolveKeepPerConsumableKind(
                hostPolicy,
                requestOptions != null ? (int?)requestOptions.KeepPerConsumableKind : null);

            List<ContainerState> communalContainers = containers
                .Where(c => c != null && !c.IsPrivate && c.DistanceMeters <= effectiveReach + 0.0001f)
                .OrderBy(c => c.DistanceMeters)
                .ThenBy(c => c.InventoryId)
                .Select(c => new ContainerState(c))
                .ToList();

            // Index containers by held GroupHash while preserving nearest-first order.
            // Each backpack item only inspects containers that actually hold its group.
            var containersByGroup = new Dictionary<int, List<ContainerState>>();
            for (int cIdx = 0; cIdx < communalContainers.Count; cIdx++)
            {
                ContainerState container = communalContainers[cIdx];
                foreach (int groupHash in container.HeldGroups)
                {
                    if (!containersByGroup.TryGetValue(groupHash, out List<ContainerState> list))
                    {
                        list = new List<ContainerState>(2);
                        containersByGroup[groupHash] = list;
                    }

                    list.Add(container);
                }
            }

            var consumableKeptCounts = new Dictionary<ConsumableReserveKind, int>();
            var transfers = new List<PlannedTransfer>();
            var touchedContainers = new HashSet<int>();
            var blockedFullByGroup = new Dictionary<int, MutableBlockCount>();
            var blockedBusyByGroup = new Dictionary<int, MutableBlockCount>();
            var seenWorldObjects = new HashSet<int>();

            int unmatchedCount = 0;
            int protectedCount = 0;
            int transferLimitSkippedCount = 0;

            foreach (BackpackItemSnapshot item in items)
            {
                if (item == null || !seenWorldObjects.Add(item.WorldObjectId))
                {
                    continue;
                }

                if (item.IsLocked || item.IsProtectedItem)
                {
                    protectedCount++;
                    continue;
                }

                if (item.ConsumableKind != ConsumableReserveKind.None && keepPerConsumable > 0)
                {
                    consumableKeptCounts.TryGetValue(item.ConsumableKind, out int keptSoFar);
                    if (keptSoFar < keepPerConsumable)
                    {
                        consumableKeptCounts[item.ConsumableKind] = keptSoFar + 1;
                        protectedCount++;
                        continue;
                    }
                }

                ContainerState bestFreeMatch = null;
                bool hasMatchingBusyWithSpace = false;
                bool hasAnyMatchingContainer = false;

                if (containersByGroup.TryGetValue(item.GroupHash, out List<ContainerState> matchingContainers))
                {
                    hasAnyMatchingContainer = matchingContainers.Count > 0;
                    for (int mIdx = 0; mIdx < matchingContainers.Count; mIdx++)
                    {
                        ContainerState container = matchingContainers[mIdx];
                        if (container.Snapshot.IsBusyByOtherPlayer)
                        {
                            if (container.RemainingFreeSlots > 0)
                            {
                                hasMatchingBusyWithSpace = true;
                            }

                            continue;
                        }

                        if (container.RemainingFreeSlots > 0)
                        {
                            bestFreeMatch = container;
                            break;
                        }
                    }
                }

                if (bestFreeMatch != null)
                {
                    if (hostPolicy.MaxItemsPerTransfer > 0 && transfers.Count >= hostPolicy.MaxItemsPerTransfer)
                    {
                        transferLimitSkippedCount++;
                        continue;
                    }

                    bestFreeMatch.RemainingFreeSlots--;
                    touchedContainers.Add(bestFreeMatch.Snapshot.InventoryId);
                    transfers.Add(new PlannedTransfer(
                        item.WorldObjectId,
                        item.GroupHash,
                        item.DisplayName,
                        bestFreeMatch.Snapshot.InventoryId,
                        bestFreeMatch.Snapshot.Label));
                }
                else if (hasMatchingBusyWithSpace)
                {
                    IncrementBlock(blockedBusyByGroup, item.GroupHash, item.DisplayName);
                }
                else if (hasAnyMatchingContainer)
                {
                    IncrementBlock(blockedFullByGroup, item.GroupHash, item.DisplayName);
                }
                else
                {
                    unmatchedCount++;
                }
            }

            return new DepositPlanResult(
                transfers,
                touchedContainers.Count,
                ToSortedBlockCounts(blockedFullByGroup),
                ToSortedBlockCounts(blockedBusyByGroup),
                unmatchedCount,
                protectedCount,
                transferLimitSkippedCount);
        }

        private static void IncrementBlock(Dictionary<int, MutableBlockCount> map, int groupHash, string displayName)
        {
            if (map.TryGetValue(groupHash, out MutableBlockCount existing))
            {
                existing.Count++;
            }
            else
            {
                map[groupHash] = new MutableBlockCount(groupHash, displayName, 1);
            }
        }

        private static IReadOnlyList<ItemBlockCount> ToSortedBlockCounts(Dictionary<int, MutableBlockCount> map)
        {
            if (map.Count == 0)
            {
                return Array.Empty<ItemBlockCount>();
            }

            return map.Values
                .OrderByDescending(x => x.Count)
                .ThenBy(x => x.DisplayName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(x => x.GroupHash)
                .Select(x => new ItemBlockCount(x.GroupHash, x.DisplayName, x.Count))
                .ToList();
        }

        private sealed class ContainerState
        {
            public HashSet<int> HeldGroups { get; }
            public ContainerSnapshot Snapshot { get; }
            public int RemainingFreeSlots { get; set; }

            public ContainerState(ContainerSnapshot snapshot)
            {
                Snapshot = snapshot;
                RemainingFreeSlots = snapshot.FreeSlots;
                HeldGroups = new HashSet<int>(snapshot.ItemGroupHashes);
            }
        }

        private sealed class MutableBlockCount
        {
            public int GroupHash { get; }
            public string DisplayName { get; }
            public int Count { get; set; }

            public MutableBlockCount(int groupHash, string displayName, int count)
            {
                GroupHash = groupHash;
                DisplayName = displayName;
                Count = count;
            }
        }
    }
}

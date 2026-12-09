using System;
using System.Collections.Generic;
using System.Linq;

namespace QolCraftPlanetCrafter.Logic
{
    public static class DepositPlanner
    {
        private static readonly ConsumableReserveKind[] ConsumableOrder =
        {
            ConsumableReserveKind.Drinkable,
            ConsumableReserveKind.Breathable,
            ConsumableReserveKind.Eatable,
            ConsumableReserveKind.Purify
        };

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

        public static ConsumableTargetStock ResolveConsumableTargets(
            QuickDepositPolicy hostPolicy,
            QuickDepositRequestOptions requestOptions)
        {
            if (hostPolicy == null)
            {
                throw new ArgumentNullException(nameof(hostPolicy));
            }

            if (requestOptions != null && requestOptions.ConsumableTargets != null)
            {
                return requestOptions.ConsumableTargets;
            }

            int keep = ResolveKeepPerConsumableKind(
                hostPolicy,
                requestOptions != null ? (int?)requestOptions.KeepPerConsumableKind : null);
            return ConsumableTargetStock.Uniform(keep);
        }

        public static DepositPlanResult Plan(
            IReadOnlyList<BackpackItemSnapshot> backpackItems,
            IReadOnlyList<ContainerSnapshot> nearbyContainers,
            QuickDepositPolicy hostPolicy,
            QuickDepositRequestOptions requestOptions = null,
            int backpackCapacity = -1)
        {
            if (hostPolicy == null)
            {
                throw new ArgumentNullException(nameof(hostPolicy));
            }

            IReadOnlyList<BackpackItemSnapshot> items = backpackItems ?? Array.Empty<BackpackItemSnapshot>();
            IReadOnlyList<ContainerSnapshot> containers = nearbyContainers ?? Array.Empty<ContainerSnapshot>();

            bool restockActive = hostPolicy.AllowRestock
                && requestOptions != null
                && requestOptions.RestockEnabled;
            bool pullFromProducers = restockActive
                && hostPolicy.AllowProducerRestock
                && requestOptions.PullFromProducers;

            if (!hostPolicy.Enabled || (items.Count == 0 && !restockActive))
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
            ConsumableTargetStock targets = ResolveConsumableTargets(hostPolicy, requestOptions);

            var lockedWorldObjectIds = new HashSet<int>();
            if (requestOptions != null && requestOptions.LockedWorldObjectIds != null)
            {
                for (int i = 0; i < requestOptions.LockedWorldObjectIds.Count; i++)
                {
                    int id = requestOptions.LockedWorldObjectIds[i];
                    if (id > 0)
                    {
                        lockedWorldObjectIds.Add(id);
                    }
                }
            }

            // Deduplicate backpack items while preserving input order.
            var uniqueBackpackItems = new List<BackpackItemSnapshot>(items.Count);
            var seenBackpackIds = new HashSet<int>();
            for (int i = 0; i < items.Count; i++)
            {
                BackpackItemSnapshot item = items[i];
                if (item != null && seenBackpackIds.Add(item.WorldObjectId))
                {
                    uniqueBackpackItems.Add(item);
                }
            }

            // Step 0: Determine protected items (vanilla-locked, indestructible, Alt+Click locked)
            // and keep the highest-QualityScore items up to each consumable category's target stock.
            var protectedIds = new HashSet<int>();
            var ownedConsumableCounts = new Dictionary<ConsumableReserveKind, int>();
            var candidatesByConsumable = new Dictionary<ConsumableReserveKind, List<BackpackItemSnapshot>>();

            for (int i = 0; i < uniqueBackpackItems.Count; i++)
            {
                BackpackItemSnapshot item = uniqueBackpackItems[i];
                bool hardProtected = item.IsLocked
                    || item.IsProtectedItem
                    || lockedWorldObjectIds.Contains(item.WorldObjectId);

                if (hardProtected)
                {
                    protectedIds.Add(item.WorldObjectId);
                    if (item.ConsumableKind != ConsumableReserveKind.None)
                    {
                        ownedConsumableCounts.TryGetValue(item.ConsumableKind, out int count);
                        ownedConsumableCounts[item.ConsumableKind] = count + 1;
                    }

                    continue;
                }

                if (item.ConsumableKind != ConsumableReserveKind.None)
                {
                    if (!candidatesByConsumable.TryGetValue(item.ConsumableKind, out List<BackpackItemSnapshot> list))
                    {
                        list = new List<BackpackItemSnapshot>();
                        candidatesByConsumable[item.ConsumableKind] = list;
                    }

                    list.Add(item);
                }
            }

            // Quality-first reserve selection: keep highest QualityScore consumables up to target,
            // leaving lower-quality extras eligible for Phase 1 deposit.
            for (int k = 0; k < ConsumableOrder.Length; k++)
            {
                ConsumableReserveKind kind = ConsumableOrder[k];
                int target = targets.GetTarget(kind);
                if (target <= 0 || !candidatesByConsumable.TryGetValue(kind, out List<BackpackItemSnapshot> candidates))
                {
                    continue;
                }

                ownedConsumableCounts.TryGetValue(kind, out int alreadyOwned);
                int stillToKeep = target - alreadyOwned;
                if (stillToKeep <= 0)
                {
                    continue;
                }

                candidates.Sort((a, b) =>
                {
                    int qualityCmp = b.QualityScore.CompareTo(a.QualityScore);
                    if (qualityCmp != 0)
                    {
                        return qualityCmp;
                    }

                    return a.WorldObjectId.CompareTo(b.WorldObjectId);
                });

                int take = Math.Min(stillToKeep, candidates.Count);
                for (int i = 0; i < take; i++)
                {
                    protectedIds.Add(candidates[i].WorldObjectId);
                }

                ownedConsumableCounts[kind] = alreadyOwned + take;
            }

            // Partition accessible in-reach containers.
            List<ContainerState> inRangeContainers = containers
                .Where(c => c != null && !c.IsPrivate && c.DistanceMeters <= effectiveReach + 0.0001f)
                .OrderBy(c => c.DistanceMeters)
                .ThenBy(c => c.InventoryId)
                .Select(c => new ContainerState(c))
                .ToList();

            // Index CommunalStorage containers ONLY by held GroupHash for Phase 1 pushes.
            // ProducerOutput machines NEVER receive Quick Deposit pushes.
            var depositContainersByGroup = new Dictionary<int, List<ContainerState>>();
            for (int cIdx = 0; cIdx < inRangeContainers.Count; cIdx++)
            {
                ContainerState container = inRangeContainers[cIdx];
                if (container.Snapshot.Role != ContainerRole.CommunalStorage)
                {
                    continue;
                }

                foreach (int groupHash in container.HeldGroups)
                {
                    if (!depositContainersByGroup.TryGetValue(groupHash, out List<ContainerState> list))
                    {
                        list = new List<ContainerState>(2);
                        depositContainersByGroup[groupHash] = list;
                    }

                    list.Add(container);
                }
            }

            // Phase 1: Quick Deposit extras into matching communal storage lockers.
            var transfers = new List<PlannedTransfer>();
            var touchedDepositContainers = new HashSet<int>();
            var blockedFullByGroup = new Dictionary<int, MutableBlockCount>();
            var blockedBusyByGroup = new Dictionary<int, MutableBlockCount>();
            var depositedIds = new HashSet<int>();

            int unmatchedCount = 0;
            int protectedCount = 0;
            int transferLimitSkippedCount = 0;
            int totalMovesPlanned = 0;

            for (int i = 0; i < uniqueBackpackItems.Count; i++)
            {
                BackpackItemSnapshot item = uniqueBackpackItems[i];
                if (protectedIds.Contains(item.WorldObjectId))
                {
                    protectedCount++;
                    continue;
                }

                ContainerState bestFreeMatch = null;
                bool hasMatchingBusyWithSpace = false;
                bool hasAnyMatchingContainer = false;

                if (depositContainersByGroup.TryGetValue(item.GroupHash, out List<ContainerState> matchingContainers))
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
                    if (hostPolicy.MaxItemsPerTransfer > 0 && totalMovesPlanned >= hostPolicy.MaxItemsPerTransfer)
                    {
                        transferLimitSkippedCount++;
                        continue;
                    }

                    bestFreeMatch.RemainingFreeSlots--;
                    touchedDepositContainers.Add(bestFreeMatch.Snapshot.InventoryId);
                    depositedIds.Add(item.WorldObjectId);
                    totalMovesPlanned++;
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
                    if (item.ConsumableKind != ConsumableReserveKind.None)
                    {
                        ownedConsumableCounts.TryGetValue(item.ConsumableKind, out int count);
                        ownedConsumableCounts[item.ConsumableKind] = count + 1;
                    }
                }
                else if (hasAnyMatchingContainer)
                {
                    IncrementBlock(blockedFullByGroup, item.GroupHash, item.DisplayName);
                    if (item.ConsumableKind != ConsumableReserveKind.None)
                    {
                        ownedConsumableCounts.TryGetValue(item.ConsumableKind, out int count);
                        ownedConsumableCounts[item.ConsumableKind] = count + 1;
                    }
                }
                else
                {
                    unmatchedCount++;
                    if (item.ConsumableKind != ConsumableReserveKind.None)
                    {
                        ownedConsumableCounts.TryGetValue(item.ConsumableKind, out int count);
                        ownedConsumableCounts[item.ConsumableKind] = count + 1;
                    }
                }
            }

            // Phase 2: Restock consumable shortfalls from nearby CommunalStorage AND (if enabled) ProducerOutput.
            // Slots freed by Phase 1 deposits are immediately usable here.
            var restockTransfers = new List<PlannedRestockTransfer>();
            var touchedRestockSources = new HashSet<int>();
            var restockedByGroup = new Dictionary<int, MutableBlockCount>();
            var shortfalls = new List<ItemBlockCount>();
            int backpackFullForRestockCount = 0;

            if (restockActive)
            {
                int remainingBackpackSlots = backpackCapacity >= 0
                    ? Math.Max(0, backpackCapacity - (uniqueBackpackItems.Count - transfers.Count))
                    : int.MaxValue;

                var claimedPullIds = new HashSet<int>(depositedIds);
                for (int i = 0; i < uniqueBackpackItems.Count; i++)
                {
                    claimedPullIds.Add(uniqueBackpackItems[i].WorldObjectId);
                }

                // Collect pullable items grouped by ConsumableReserveKind.
                var pullPoolByKind = new Dictionary<ConsumableReserveKind, List<PullCandidate>>();
                for (int cIdx = 0; cIdx < inRangeContainers.Count; cIdx++)
                {
                    ContainerSnapshot snap = inRangeContainers[cIdx].Snapshot;
                    if (snap.IsBusyByOtherPlayer)
                    {
                        continue;
                    }

                    if (snap.Role == ContainerRole.ProducerOutput && !pullFromProducers)
                    {
                        continue;
                    }

                    IReadOnlyList<ContainerItemSnapshot> containerItems = snap.Items;
                    for (int itemIdx = 0; itemIdx < containerItems.Count; itemIdx++)
                    {
                        ContainerItemSnapshot item = containerItems[itemIdx];
                        if (item == null || item.IsLocked || item.ConsumableKind == ConsumableReserveKind.None)
                        {
                            continue;
                        }

                        if (!pullPoolByKind.TryGetValue(item.ConsumableKind, out List<PullCandidate> list))
                        {
                            list = new List<PullCandidate>();
                            pullPoolByKind[item.ConsumableKind] = list;
                        }

                        list.Add(new PullCandidate(item, snap));
                    }
                }

                for (int k = 0; k < ConsumableOrder.Length; k++)
                {
                    ConsumableReserveKind kind = ConsumableOrder[k];
                    int target = targets.GetTarget(kind);
                    if (target <= 0)
                    {
                        continue;
                    }

                    ownedConsumableCounts.TryGetValue(kind, out int owned);
                    int needed = target - owned;
                    if (needed <= 0)
                    {
                        continue;
                    }

                    int pulledForKind = 0;
                    if (pullPoolByKind.TryGetValue(kind, out List<PullCandidate> pool) && pool.Count > 0)
                    {
                        // Hierarchy:
                        // 1. Highest QualityScore first (e.g., High Quality Food > Beans > Squash > Eggplant)
                        // 2. ProducerOutput before CommunalStorage within the same quality tier (keeps Water Collectors & Auto-Crafters flowing)
                        // 3. Nearest container first, then InventoryId, then WorldObjectId for strict determinism
                        pool.Sort((a, b) =>
                        {
                            int qualityCmp = b.Item.QualityScore.CompareTo(a.Item.QualityScore);
                            if (qualityCmp != 0)
                            {
                                return qualityCmp;
                            }

                            int roleA = a.Container.Role == ContainerRole.ProducerOutput ? 0 : 1;
                            int roleB = b.Container.Role == ContainerRole.ProducerOutput ? 0 : 1;
                            int roleCmp = roleA.CompareTo(roleB);
                            if (roleCmp != 0)
                            {
                                return roleCmp;
                            }

                            int distCmp = a.Container.DistanceMeters.CompareTo(b.Container.DistanceMeters);
                            if (distCmp != 0)
                            {
                                return distCmp;
                            }

                            int invCmp = a.Container.InventoryId.CompareTo(b.Container.InventoryId);
                            if (invCmp != 0)
                            {
                                return invCmp;
                            }

                            return a.Item.WorldObjectId.CompareTo(b.Item.WorldObjectId);
                        });

                        for (int pIdx = 0; pIdx < pool.Count && pulledForKind < needed; pIdx++)
                        {
                            PullCandidate candidate = pool[pIdx];
                            if (claimedPullIds.Contains(candidate.Item.WorldObjectId))
                            {
                                continue;
                            }

                            if (hostPolicy.MaxItemsPerTransfer > 0 && totalMovesPlanned >= hostPolicy.MaxItemsPerTransfer)
                            {
                                transferLimitSkippedCount++;
                                break;
                            }

                            if (remainingBackpackSlots <= 0)
                            {
                                backpackFullForRestockCount += needed - pulledForKind;
                                pulledForKind = needed; // accounted for as backpack-full rather than low-stock
                                break;
                            }

                            claimedPullIds.Add(candidate.Item.WorldObjectId);
                            remainingBackpackSlots--;
                            totalMovesPlanned++;
                            pulledForKind++;
                            touchedRestockSources.Add(candidate.Container.InventoryId);
                            IncrementBlock(restockedByGroup, candidate.Item.GroupHash, candidate.Item.DisplayName);

                            restockTransfers.Add(new PlannedRestockTransfer(
                                candidate.Item.WorldObjectId,
                                candidate.Item.GroupHash,
                                candidate.Item.DisplayName,
                                candidate.Container.InventoryId,
                                candidate.Container.Label,
                                candidate.Container.Role,
                                candidate.Item.QualityScore,
                                kind));
                        }
                    }

                    int missing = needed - pulledForKind;
                    if (missing > 0)
                    {
                        shortfalls.Add(new ItemBlockCount(
                            -(int)kind,
                            ConsumableTargetStock.GetCategoryLabel(kind),
                            missing));
                    }
                }
            }

            return new DepositPlanResult(
                transfers,
                touchedDepositContainers.Count,
                ToSortedBlockCounts(blockedFullByGroup),
                ToSortedBlockCounts(blockedBusyByGroup),
                unmatchedCount,
                protectedCount,
                transferLimitSkippedCount,
                restockTransfers,
                touchedRestockSources.Count,
                ToSortedBlockCounts(restockedByGroup),
                shortfalls,
                backpackFullForRestockCount);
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

        private readonly struct PullCandidate
        {
            public ContainerItemSnapshot Item { get; }
            public ContainerSnapshot Container { get; }

            public PullCandidate(ContainerItemSnapshot item, ContainerSnapshot container)
            {
                Item = item;
                Container = container;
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

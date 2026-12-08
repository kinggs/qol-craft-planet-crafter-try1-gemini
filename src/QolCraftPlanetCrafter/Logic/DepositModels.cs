using System;
using System.Collections.Generic;

namespace QolCraftPlanetCrafter.Logic
{
    public enum ConsumableReserveKind
    {
        None = 0,
        Drinkable = 1,
        Breathable = 2,
        Eatable = 3,
        Purify = 4
    }

    public sealed class BackpackItemSnapshot
    {
        public int WorldObjectId { get; }
        public int GroupHash { get; }
        public string GroupId { get; }
        public string DisplayName { get; }
        public bool IsLocked { get; }
        public bool IsProtectedItem { get; }
        public ConsumableReserveKind ConsumableKind { get; }

        public BackpackItemSnapshot(
            int worldObjectId,
            int groupHash,
            string groupId,
            string displayName,
            bool isLocked,
            bool isProtectedItem,
            ConsumableReserveKind consumableKind)
        {
            WorldObjectId = worldObjectId;
            GroupHash = groupHash;
            GroupId = groupId ?? string.Empty;
            DisplayName = string.IsNullOrWhiteSpace(displayName) ? (groupId ?? "Item") : displayName;
            IsLocked = isLocked;
            IsProtectedItem = isProtectedItem;
            ConsumableKind = consumableKind;
        }
    }

    public sealed class ContainerSnapshot
    {
        public int InventoryId { get; }
        public int WorldObjectId { get; }
        public string Label { get; }
        public int Capacity { get; }
        public bool IsPrivate { get; }
        public bool IsBusyByOtherPlayer { get; }
        public float DistanceMeters { get; }
        public IReadOnlyList<int> ItemGroupHashes { get; }

        public ContainerSnapshot(
            int inventoryId,
            int worldObjectId,
            string label,
            int capacity,
            bool isPrivate,
            bool isBusyByOtherPlayer,
            float distanceMeters,
            IReadOnlyList<int> itemGroupHashes)
        {
            InventoryId = inventoryId;
            WorldObjectId = worldObjectId;
            Label = label ?? string.Empty;
            Capacity = Math.Max(0, capacity);
            IsPrivate = isPrivate;
            IsBusyByOtherPlayer = isBusyByOtherPlayer;
            DistanceMeters = distanceMeters;
            ItemGroupHashes = itemGroupHashes ?? Array.Empty<int>();
        }

        public int FreeSlots => Math.Max(0, Capacity - ItemGroupHashes.Count);
    }

    public sealed class QuickDepositPolicy
    {
        public bool Enabled { get; }
        public float MaxReachMeters { get; }
        public int MaxItemsPerTransfer { get; }
        public bool RequireLineOfSight { get; }
        public int DefaultKeepPerConsumableKind { get; }

        public QuickDepositPolicy(
            bool enabled,
            float maxReachMeters,
            int maxItemsPerTransfer,
            bool requireLineOfSight,
            int defaultKeepPerConsumableKind)
        {
            Enabled = enabled;
            MaxReachMeters = ClampReach(maxReachMeters);
            MaxItemsPerTransfer = Math.Max(0, maxItemsPerTransfer);
            RequireLineOfSight = requireLineOfSight;
            DefaultKeepPerConsumableKind = ClampKeepCount(defaultKeepPerConsumableKind);
        }

        public static QuickDepositPolicy Default => new QuickDepositPolicy(
            enabled: true,
            maxReachMeters: 10f,
            maxItemsPerTransfer: 0,
            requireLineOfSight: false,
            defaultKeepPerConsumableKind: 1);

        public static float ClampReach(float reach)
        {
            if (float.IsNaN(reach) || float.IsInfinity(reach))
            {
                return 10f;
            }

            if (reach < 1f)
            {
                return 1f;
            }

            if (reach > 50f)
            {
                return 50f;
            }

            return reach;
        }

        public static int ClampKeepCount(int count)
        {
            if (count < 0)
            {
                return 0;
            }

            if (count > 20)
            {
                return 20;
            }

            return count;
        }
    }

    public sealed class QuickDepositRequestOptions
    {
        public float RequestedReachMeters { get; }
        public int KeepPerConsumableKind { get; }

        public QuickDepositRequestOptions(float requestedReachMeters, int keepPerConsumableKind)
        {
            RequestedReachMeters = requestedReachMeters;
            KeepPerConsumableKind = keepPerConsumableKind;
        }
    }

    public sealed class PlannedTransfer
    {
        public int WorldObjectId { get; }
        public int GroupHash { get; }
        public string DisplayName { get; }
        public int TargetInventoryId { get; }
        public string TargetLabel { get; }

        public PlannedTransfer(
            int worldObjectId,
            int groupHash,
            string displayName,
            int targetInventoryId,
            string targetLabel)
        {
            WorldObjectId = worldObjectId;
            GroupHash = groupHash;
            DisplayName = displayName ?? string.Empty;
            TargetInventoryId = targetInventoryId;
            TargetLabel = targetLabel ?? string.Empty;
        }
    }

    public sealed class ItemBlockCount
    {
        public int GroupHash { get; }
        public string DisplayName { get; }
        public int Count { get; }

        public ItemBlockCount(int groupHash, string displayName, int count)
        {
            GroupHash = groupHash;
            DisplayName = displayName ?? string.Empty;
            Count = count;
        }
    }

    public sealed class DepositPlanResult
    {
        public IReadOnlyList<PlannedTransfer> Transfers { get; }
        public int DestinationCount { get; }
        public IReadOnlyList<ItemBlockCount> BlockedByFull { get; }
        public IReadOnlyList<ItemBlockCount> BlockedByBusy { get; }
        public int UnmatchedCount { get; }
        public int ProtectedCount { get; }
        public int TransferLimitSkippedCount { get; }

        public int DepositedCount => Transfers.Count;

        public DepositPlanResult(
            IReadOnlyList<PlannedTransfer> transfers,
            int destinationCount,
            IReadOnlyList<ItemBlockCount> blockedByFull,
            IReadOnlyList<ItemBlockCount> blockedByBusy,
            int unmatchedCount,
            int protectedCount,
            int transferLimitSkippedCount)
        {
            Transfers = transfers ?? Array.Empty<PlannedTransfer>();
            DestinationCount = destinationCount;
            BlockedByFull = blockedByFull ?? Array.Empty<ItemBlockCount>();
            BlockedByBusy = blockedByBusy ?? Array.Empty<ItemBlockCount>();
            UnmatchedCount = unmatchedCount;
            ProtectedCount = protectedCount;
            TransferLimitSkippedCount = transferLimitSkippedCount;
        }
    }
}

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

    public enum ContainerRole
    {
        /// <summary>
        /// Communal player storage locker/crate: accepts Quick Deposit (push) and supplies Restock (pull).
        /// </summary>
        CommunalStorage = 0,

        /// <summary>
        /// Output-only producer machine (e.g. Water Collector, Auto-Crafter, Extractor, Beehive):
        /// NEVER receives Quick Deposit pushes, safe for Restock pulls when enabled.
        /// </summary>
        ProducerOutput = 1
    }

    public sealed class ConsumableTargetStock
    {
        public int Water { get; }
        public int Oxygen { get; }
        public int Food { get; }
        public int Purify { get; }

        public ConsumableTargetStock(int water, int oxygen, int food, int purify)
        {
            Water = QuickDepositPolicy.ClampKeepCount(water);
            Oxygen = QuickDepositPolicy.ClampKeepCount(oxygen);
            Food = QuickDepositPolicy.ClampKeepCount(food);
            Purify = QuickDepositPolicy.ClampKeepCount(purify);
        }

        public static ConsumableTargetStock Default => new ConsumableTargetStock(1, 1, 1, 0);

        public static ConsumableTargetStock Uniform(int count)
        {
            int clamped = QuickDepositPolicy.ClampKeepCount(count);
            return new ConsumableTargetStock(clamped, clamped, clamped, clamped);
        }

        public int GetTarget(ConsumableReserveKind kind)
        {
            switch (kind)
            {
                case ConsumableReserveKind.Drinkable:
                    return Water;
                case ConsumableReserveKind.Breathable:
                    return Oxygen;
                case ConsumableReserveKind.Eatable:
                    return Food;
                case ConsumableReserveKind.Purify:
                    return Purify;
                default:
                    return 0;
            }
        }

        public static string GetCategoryLabel(ConsumableReserveKind kind)
        {
            switch (kind)
            {
                case ConsumableReserveKind.Drinkable:
                    return "Water";
                case ConsumableReserveKind.Breathable:
                    return "Oxygen";
                case ConsumableReserveKind.Eatable:
                    return "Food";
                case ConsumableReserveKind.Purify:
                    return "Purify";
                default:
                    return "Item";
            }
        }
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
        public int QualityScore { get; }

        public BackpackItemSnapshot(
            int worldObjectId,
            int groupHash,
            string groupId,
            string displayName,
            bool isLocked,
            bool isProtectedItem,
            ConsumableReserveKind consumableKind,
            int qualityScore = 0)
        {
            WorldObjectId = worldObjectId;
            GroupHash = groupHash;
            GroupId = groupId ?? string.Empty;
            DisplayName = string.IsNullOrWhiteSpace(displayName) ? (groupId ?? "Item") : displayName;
            IsLocked = isLocked;
            IsProtectedItem = isProtectedItem;
            ConsumableKind = consumableKind;
            QualityScore = qualityScore;
        }
    }

    public sealed class ContainerItemSnapshot
    {
        public int WorldObjectId { get; }
        public int GroupHash { get; }
        public string DisplayName { get; }
        public bool IsLocked { get; }
        public ConsumableReserveKind ConsumableKind { get; }
        public int QualityScore { get; }

        public ContainerItemSnapshot(
            int worldObjectId,
            int groupHash,
            string displayName,
            bool isLocked,
            ConsumableReserveKind consumableKind,
            int qualityScore = 0)
        {
            WorldObjectId = worldObjectId;
            GroupHash = groupHash;
            DisplayName = string.IsNullOrWhiteSpace(displayName) ? "Item" : displayName;
            IsLocked = isLocked;
            ConsumableKind = consumableKind;
            QualityScore = qualityScore;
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
        public ContainerRole Role { get; }
        public IReadOnlyList<int> ItemGroupHashes { get; }
        public IReadOnlyList<ContainerItemSnapshot> Items { get; }

        public ContainerSnapshot(
            int inventoryId,
            int worldObjectId,
            string label,
            int capacity,
            bool isPrivate,
            bool isBusyByOtherPlayer,
            float distanceMeters,
            IReadOnlyList<int> itemGroupHashes,
            ContainerRole role = ContainerRole.CommunalStorage,
            IReadOnlyList<ContainerItemSnapshot> items = null)
        {
            InventoryId = inventoryId;
            WorldObjectId = worldObjectId;
            Label = label ?? string.Empty;
            Capacity = Math.Max(0, capacity);
            IsPrivate = isPrivate;
            IsBusyByOtherPlayer = isBusyByOtherPlayer;
            DistanceMeters = distanceMeters;
            Role = role;
            Items = items ?? Array.Empty<ContainerItemSnapshot>();

            if (itemGroupHashes != null)
            {
                ItemGroupHashes = itemGroupHashes;
            }
            else if (Items.Count > 0)
            {
                var derived = new int[Items.Count];
                for (int i = 0; i < Items.Count; i++)
                {
                    derived[i] = Items[i].GroupHash;
                }

                ItemGroupHashes = derived;
            }
            else
            {
                ItemGroupHashes = Array.Empty<int>();
            }
        }

        public int FreeSlots => Math.Max(0, Capacity - ItemGroupHashes.Count);
    }

    public sealed class QuickDepositPolicy
    {
        public const float DefaultReachMeters = 20f;
        public const float MinAllowedReachMeters = 1f;
        public const float MaxAllowedReachMeters = 100f;

        public bool Enabled { get; }
        public float MaxReachMeters { get; }
        public int MaxItemsPerTransfer { get; }
        public bool RequireLineOfSight { get; }
        public int DefaultKeepPerConsumableKind { get; }
        public bool AllowRestock { get; }
        public bool AllowProducerRestock { get; }

        public QuickDepositPolicy(
            bool enabled,
            float maxReachMeters,
            int maxItemsPerTransfer,
            bool requireLineOfSight,
            int defaultKeepPerConsumableKind,
            bool allowRestock = true,
            bool allowProducerRestock = true)
        {
            Enabled = enabled;
            MaxReachMeters = ClampReach(maxReachMeters);
            MaxItemsPerTransfer = Math.Max(0, maxItemsPerTransfer);
            RequireLineOfSight = requireLineOfSight;
            DefaultKeepPerConsumableKind = ClampKeepCount(defaultKeepPerConsumableKind);
            AllowRestock = allowRestock;
            AllowProducerRestock = allowProducerRestock;
        }

        public static QuickDepositPolicy Default => new QuickDepositPolicy(
            enabled: true,
            maxReachMeters: DefaultReachMeters,
            maxItemsPerTransfer: 0,
            requireLineOfSight: false,
            defaultKeepPerConsumableKind: 1,
            allowRestock: true,
            allowProducerRestock: true);

        public static float ClampReach(float reach)
        {
            if (float.IsNaN(reach) || float.IsInfinity(reach))
            {
                return DefaultReachMeters;
            }

            if (reach < MinAllowedReachMeters)
            {
                return MinAllowedReachMeters;
            }

            if (reach > MaxAllowedReachMeters)
            {
                return MaxAllowedReachMeters;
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
        public bool RestockEnabled { get; }
        public bool PullFromProducers { get; }
        public ConsumableTargetStock ConsumableTargets { get; }
        public IReadOnlyList<int> LockedWorldObjectIds { get; }

        public QuickDepositRequestOptions(
            float requestedReachMeters,
            int keepPerConsumableKind,
            bool restockEnabled = false,
            bool pullFromProducers = true,
            ConsumableTargetStock consumableTargets = null,
            IReadOnlyList<int> lockedWorldObjectIds = null)
        {
            RequestedReachMeters = requestedReachMeters;
            KeepPerConsumableKind = QuickDepositPolicy.ClampKeepCount(keepPerConsumableKind);
            RestockEnabled = restockEnabled;
            PullFromProducers = pullFromProducers;
            ConsumableTargets = consumableTargets ?? ConsumableTargetStock.Uniform(KeepPerConsumableKind);
            LockedWorldObjectIds = lockedWorldObjectIds ?? Array.Empty<int>();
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

    public sealed class PlannedRestockTransfer
    {
        public int WorldObjectId { get; }
        public int GroupHash { get; }
        public string DisplayName { get; }
        public int SourceInventoryId { get; }
        public string SourceLabel { get; }
        public ContainerRole SourceRole { get; }
        public int QualityScore { get; }
        public ConsumableReserveKind ConsumableKind { get; }

        public PlannedRestockTransfer(
            int worldObjectId,
            int groupHash,
            string displayName,
            int sourceInventoryId,
            string sourceLabel,
            ContainerRole sourceRole,
            int qualityScore,
            ConsumableReserveKind consumableKind)
        {
            WorldObjectId = worldObjectId;
            GroupHash = groupHash;
            DisplayName = displayName ?? string.Empty;
            SourceInventoryId = sourceInventoryId;
            SourceLabel = sourceLabel ?? string.Empty;
            SourceRole = sourceRole;
            QualityScore = qualityScore;
            ConsumableKind = consumableKind;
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
        public IReadOnlyList<PlannedRestockTransfer> RestockTransfers { get; }
        public int RestockSourceCount { get; }
        public IReadOnlyList<ItemBlockCount> RestockedItems { get; }
        public IReadOnlyList<ItemBlockCount> Shortfalls { get; }
        public int BackpackFullForRestockCount { get; }
        public IReadOnlyList<ItemBlockCount> BlockedByFull { get; }
        public IReadOnlyList<ItemBlockCount> BlockedByBusy { get; }
        public int UnmatchedCount { get; }
        public int ProtectedCount { get; }
        public int TransferLimitSkippedCount { get; }

        public int DepositedCount => Transfers.Count;
        public int RestockedCount => RestockTransfers.Count;

        public DepositPlanResult(
            IReadOnlyList<PlannedTransfer> transfers,
            int destinationCount,
            IReadOnlyList<ItemBlockCount> blockedByFull,
            IReadOnlyList<ItemBlockCount> blockedByBusy,
            int unmatchedCount,
            int protectedCount,
            int transferLimitSkippedCount,
            IReadOnlyList<PlannedRestockTransfer> restockTransfers = null,
            int restockSourceCount = 0,
            IReadOnlyList<ItemBlockCount> restockedItems = null,
            IReadOnlyList<ItemBlockCount> shortfalls = null,
            int backpackFullForRestockCount = 0)
        {
            Transfers = transfers ?? Array.Empty<PlannedTransfer>();
            DestinationCount = destinationCount;
            RestockTransfers = restockTransfers ?? Array.Empty<PlannedRestockTransfer>();
            RestockSourceCount = restockSourceCount;
            RestockedItems = restockedItems ?? Array.Empty<ItemBlockCount>();
            Shortfalls = shortfalls ?? Array.Empty<ItemBlockCount>();
            BackpackFullForRestockCount = Math.Max(0, backpackFullForRestockCount);
            BlockedByFull = blockedByFull ?? Array.Empty<ItemBlockCount>();
            BlockedByBusy = blockedByBusy ?? Array.Empty<ItemBlockCount>();
            UnmatchedCount = unmatchedCount;
            ProtectedCount = protectedCount;
            TransferLimitSkippedCount = transferLimitSkippedCount;
        }
    }
}

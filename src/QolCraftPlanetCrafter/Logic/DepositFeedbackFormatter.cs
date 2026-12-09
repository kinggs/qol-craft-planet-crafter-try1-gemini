using System;
using System.Collections.Generic;
using System.Text;

namespace QolCraftPlanetCrafter.Logic
{
    public static class DepositFeedbackFormatter
    {
        public static string FormatOutcome(
            int depositedCount,
            int destinationCount,
            IReadOnlyList<ItemBlockCount> blockedByFull,
            IReadOnlyList<ItemBlockCount> blockedByBusy,
            int unmatchedCount,
            int protectedCount,
            int restockedCount = 0,
            IReadOnlyList<ItemBlockCount> restockedItems = null,
            IReadOnlyList<ItemBlockCount> shortfalls = null,
            int backpackFullForRestockCount = 0)
        {
            IReadOnlyList<ItemBlockCount> fullList = blockedByFull ?? Array.Empty<ItemBlockCount>();
            IReadOnlyList<ItemBlockCount> busyList = blockedByBusy ?? Array.Empty<ItemBlockCount>();
            IReadOnlyList<ItemBlockCount> restockedList = restockedItems ?? Array.Empty<ItemBlockCount>();
            IReadOnlyList<ItemBlockCount> shortfallList = shortfalls ?? Array.Empty<ItemBlockCount>();

            if (depositedCount > 0 || restockedCount > 0)
            {
                var sb = new StringBuilder();
                if (depositedCount > 0)
                {
                    sb.Append("Deposited ");
                    sb.Append(depositedCount);
                    sb.Append(depositedCount == 1 ? " item into " : " items into ");
                    sb.Append(destinationCount);
                    sb.Append(destinationCount == 1 ? " locker" : " lockers");
                }

                if (restockedCount > 0)
                {
                    if (depositedCount > 0)
                    {
                        sb.Append("; restocked ");
                    }
                    else
                    {
                        sb.Append("Restocked ");
                    }

                    if (restockedList.Count > 0)
                    {
                        sb.Append(FormatItemList(restockedList));
                    }
                    else
                    {
                        sb.Append(restockedCount);
                        sb.Append(restockedCount == 1 ? " item" : " items");
                    }
                }

                string remainder = FormatRemainderSuffix(fullList, busyList, shortfallList, backpackFullForRestockCount);
                if (!string.IsNullOrEmpty(remainder))
                {
                    sb.Append(" (");
                    sb.Append(remainder);
                    sb.Append(')');
                }

                return sb.ToString();
            }

            if (fullList.Count > 0 && busyList.Count > 0)
            {
                return AppendOptionalShortfall(
                    "Lockers full: " + FormatItemList(fullList) + "; busy: " + FormatItemList(busyList),
                    shortfallList,
                    backpackFullForRestockCount);
            }

            if (fullList.Count > 0)
            {
                return AppendOptionalShortfall(
                    "Matching lockers full: " + FormatItemList(fullList),
                    shortfallList,
                    backpackFullForRestockCount);
            }

            if (busyList.Count > 0)
            {
                return AppendOptionalShortfall(
                    "Matching lockers busy: " + FormatItemList(busyList),
                    shortfallList,
                    backpackFullForRestockCount);
            }

            if (backpackFullForRestockCount > 0)
            {
                return "Backpack full — cannot restock";
            }

            if (shortfallList.Count > 0 && unmatchedCount == 0)
            {
                return "Low stock nearby: " + FormatItemList(shortfallList);
            }

            if (unmatchedCount > 0)
            {
                return AppendOptionalShortfall("No matching lockers in reach", shortfallList, 0);
            }

            if (protectedCount > 0)
            {
                return "Only protected items in backpack";
            }

            return "Nothing to deposit";
        }

        public static string FormatPlan(DepositPlanResult result)
        {
            if (result == null)
            {
                return "Nothing to deposit";
            }

            return FormatOutcome(
                result.DepositedCount,
                result.DestinationCount,
                result.BlockedByFull,
                result.BlockedByBusy,
                result.UnmatchedCount,
                result.ProtectedCount,
                result.RestockedCount,
                result.RestockedItems,
                result.Shortfalls,
                result.BackpackFullForRestockCount);
        }

        private static string AppendOptionalShortfall(
            string baseMessage,
            IReadOnlyList<ItemBlockCount> shortfallList,
            int backpackFullForRestockCount)
        {
            string suffix = FormatRemainderSuffix(
                Array.Empty<ItemBlockCount>(),
                Array.Empty<ItemBlockCount>(),
                shortfallList,
                backpackFullForRestockCount);
            if (string.IsNullOrEmpty(suffix))
            {
                return baseMessage;
            }

            return baseMessage + " (" + suffix + ")";
        }

        private static string FormatRemainderSuffix(
            IReadOnlyList<ItemBlockCount> fullList,
            IReadOnlyList<ItemBlockCount> busyList,
            IReadOnlyList<ItemBlockCount> shortfallList,
            int backpackFullForRestockCount)
        {
            if (fullList.Count == 0 && busyList.Count == 0 && shortfallList.Count == 0 && backpackFullForRestockCount <= 0)
            {
                return string.Empty;
            }

            var parts = new List<string>(4);
            if (fullList.Count > 0)
            {
                parts.Add("full: " + FormatItemList(fullList));
            }

            if (busyList.Count > 0)
            {
                parts.Add("busy: " + FormatItemList(busyList));
            }

            if (shortfallList.Count > 0)
            {
                parts.Add("low stock: " + FormatItemList(shortfallList));
            }

            if (backpackFullForRestockCount > 0)
            {
                parts.Add("backpack full for restock");
            }

            return string.Join("; ", parts);
        }

        private static string FormatItemList(IReadOnlyList<ItemBlockCount> items, int maxShown = 3)
        {
            var sb = new StringBuilder();
            int shown = Math.Min(items.Count, maxShown);
            for (int i = 0; i < shown; i++)
            {
                if (i > 0)
                {
                    sb.Append(", ");
                }

                sb.Append(items[i].DisplayName);
                sb.Append(" x");
                sb.Append(items[i].Count);
            }

            if (items.Count > maxShown)
            {
                sb.Append(", +");
                sb.Append(items.Count - maxShown);
                sb.Append(" more");
            }

            return sb.ToString();
        }
    }
}

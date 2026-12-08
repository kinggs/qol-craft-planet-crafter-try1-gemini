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
            int protectedCount)
        {
            IReadOnlyList<ItemBlockCount> fullList = blockedByFull ?? Array.Empty<ItemBlockCount>();
            IReadOnlyList<ItemBlockCount> busyList = blockedByBusy ?? Array.Empty<ItemBlockCount>();

            if (depositedCount > 0)
            {
                var sb = new StringBuilder();
                sb.Append("Deposited ");
                sb.Append(depositedCount);
                sb.Append(depositedCount == 1 ? " item into " : " items into ");
                sb.Append(destinationCount);
                sb.Append(destinationCount == 1 ? " locker" : " lockers");

                string remainder = FormatRemainderSuffix(fullList, busyList);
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
                return "Lockers full: " + FormatItemList(fullList) + "; busy: " + FormatItemList(busyList);
            }

            if (fullList.Count > 0)
            {
                return "Matching lockers full: " + FormatItemList(fullList);
            }

            if (busyList.Count > 0)
            {
                return "Matching lockers busy: " + FormatItemList(busyList);
            }

            if (unmatchedCount > 0)
            {
                return "No matching lockers in reach";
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
                result.ProtectedCount);
        }

        private static string FormatRemainderSuffix(
            IReadOnlyList<ItemBlockCount> fullList,
            IReadOnlyList<ItemBlockCount> busyList)
        {
            if (fullList.Count == 0 && busyList.Count == 0)
            {
                return string.Empty;
            }

            var parts = new List<string>(2);
            if (fullList.Count > 0)
            {
                parts.Add("full: " + FormatItemList(fullList));
            }

            if (busyList.Count > 0)
            {
                parts.Add("busy: " + FormatItemList(busyList));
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

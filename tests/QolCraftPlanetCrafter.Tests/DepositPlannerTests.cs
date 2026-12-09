using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using QolCraftPlanetCrafter.Logic;

namespace QolCraftPlanetCrafter.Tests
{
    [TestFixture]
    public sealed class DepositPlannerTests
    {
        private const int IronHash = 1001;
        private const int TitaniumHash = 1002;
        private const int WaterHash = 2001;
        private const int OxygenHash = 2002;
        private const int FoodHash = 2003;
        private const int PurifyHash = 2004;
        private const int MagnesiumHash = 1003;

        [Test]
        public void PartialFit_TenIronSevenSlots_DepositsSevenAndReportsThreeFull()
        {
            List<BackpackItemSnapshot> backpack = Enumerable.Range(1, 10)
                .Select(id => MakeItem(id, IronHash, "Iron"))
                .ToList();

            var locker = new ContainerSnapshot(
                inventoryId: 50,
                worldObjectId: 500,
                label: "Iron",
                capacity: 10,
                isPrivate: false,
                isBusyByOtherPlayer: false,
                distanceMeters: 4f,
                itemGroupHashes: new[] { IronHash, IronHash, IronHash });

            DepositPlanResult plan = DepositPlanner.Plan(backpack, new[] { locker }, QuickDepositPolicy.Default);

            Assert.That(plan.DepositedCount, Is.EqualTo(7));
            Assert.That(plan.DestinationCount, Is.EqualTo(1));
            Assert.That(plan.BlockedByFull.Count, Is.EqualTo(1));
            Assert.That(plan.BlockedByFull[0].DisplayName, Is.EqualTo("Iron"));
            Assert.That(plan.BlockedByFull[0].Count, Is.EqualTo(3));
            Assert.That(plan.BlockedByBusy, Is.Empty);
            Assert.That(plan.UnmatchedCount, Is.EqualTo(0));
            Assert.That(plan.ProtectedCount, Is.EqualTo(0));
            Assert.That(plan.Transfers.Select(t => t.WorldObjectId).Distinct().Count(), Is.EqualTo(7));
        }

        [Test]
        public void Conservation_EveryBackpackUnitAccountedForExactlyOnce()
        {
            var backpack = new List<BackpackItemSnapshot>
            {
                MakeItem(1, IronHash, "Iron"),
                MakeItem(2, IronHash, "Iron"),
                MakeItem(3, TitaniumHash, "Titanium"),
                MakeItem(4, MagnesiumHash, "Magnesium"),
                MakeItem(5, IronHash, "Iron", isLocked: true),
                MakeItem(6, WaterHash, "Water Bottle", consumable: ConsumableReserveKind.Drinkable),
                MakeItem(7, WaterHash, "Water Bottle", consumable: ConsumableReserveKind.Drinkable)
            };

            var ironLocker = new ContainerSnapshot(10, 100, "Iron", 2, false, false, 3f, new[] { IronHash });
            var titaniumBusy = new ContainerSnapshot(11, 101, "Titanium", 5, false, true, 4f, new[] { TitaniumHash });
            var waterLocker = new ContainerSnapshot(12, 102, "Water", 5, false, false, 5f, new[] { WaterHash });

            DepositPlanResult plan = DepositPlanner.Plan(
                backpack,
                new[] { ironLocker, titaniumBusy, waterLocker },
                QuickDepositPolicy.Default);

            int totalAccounted =
                plan.DepositedCount
                + plan.BlockedByFull.Sum(x => x.Count)
                + plan.BlockedByBusy.Sum(x => x.Count)
                + plan.UnmatchedCount
                + plan.ProtectedCount
                + plan.TransferLimitSkippedCount;

            Assert.That(totalAccounted, Is.EqualTo(backpack.Count));
            Assert.That(plan.DepositedCount, Is.EqualTo(2)); // 1 Iron + 1 spare Water
            Assert.That(plan.BlockedByFull.Sum(x => x.Count), Is.EqualTo(1)); // 2nd Iron
            Assert.That(plan.BlockedByBusy.Sum(x => x.Count), Is.EqualTo(1)); // Titanium in busy locker
            Assert.That(plan.UnmatchedCount, Is.EqualTo(1)); // Magnesium
            Assert.That(plan.ProtectedCount, Is.EqualTo(2)); // locked Iron + 1 reserved Water
        }

        [Test]
        public void ConsumableReserve_KeepsOneOfEachKindAndDepositsExtras()
        {
            var backpack = new List<BackpackItemSnapshot>
            {
                MakeItem(1, WaterHash, "Water", consumable: ConsumableReserveKind.Drinkable),
                MakeItem(2, WaterHash, "Water", consumable: ConsumableReserveKind.Drinkable),
                MakeItem(3, OxygenHash, "Oxygen Capsule", consumable: ConsumableReserveKind.Breathable),
                MakeItem(4, FoodHash, "Space Food", consumable: ConsumableReserveKind.Eatable),
                MakeItem(5, FoodHash, "Beans", consumable: ConsumableReserveKind.Eatable),
                MakeItem(6, PurifyHash, "Purify", consumable: ConsumableReserveKind.Purify),
                MakeItem(7, PurifyHash, "Purify", consumable: ConsumableReserveKind.Purify)
            };

            var suppliesLocker = new ContainerSnapshot(
                inventoryId: 20,
                worldObjectId: 200,
                label: "Supplies",
                capacity: 20,
                isPrivate: false,
                isBusyByOtherPlayer: false,
                distanceMeters: 2f,
                itemGroupHashes: new[] { WaterHash, OxygenHash, FoodHash, PurifyHash });

            DepositPlanResult plan = DepositPlanner.Plan(backpack, new[] { suppliesLocker }, QuickDepositPolicy.Default);

            Assert.That(plan.ProtectedCount, Is.EqualTo(4));
            Assert.That(plan.DepositedCount, Is.EqualTo(3));
            Assert.That(plan.Transfers.Select(t => t.WorldObjectId), Is.EquivalentTo(new[] { 2, 5, 7 }));
        }

        [Test]
        public void PrivateLockers_AreCompletelyExcluded()
        {
            Assert.That(ContainerFilter.IsPrivateLabel("Kenny [private]"), Is.True);
            Assert.That(ContainerFilter.IsPrivateLabel("private"), Is.True);
            Assert.That(ContainerFilter.IsPrivateLabel("Private"), Is.True);
            Assert.That(ContainerFilter.IsPrivateLabel("Kenny Private"), Is.True);
            Assert.That(ContainerFilter.IsPrivateLabel("Iron (private)"), Is.True);
            Assert.That(ContainerFilter.IsPrivateLabel("Deprived"), Is.False);
            Assert.That(ContainerFilter.IsPrivateLabel("Iron"), Is.False);

            var backpack = new List<BackpackItemSnapshot>
            {
                MakeItem(1, IronHash, "Iron")
            };

            var bracketPrivateLocker = new ContainerSnapshot(
                inventoryId: 30,
                worldObjectId: 300,
                label: "Kenny [private]",
                capacity: 20,
                isPrivate: ContainerFilter.IsPrivateLabel("Kenny [private]"),
                isBusyByOtherPlayer: false,
                distanceMeters: 2f,
                itemGroupHashes: new[] { IronHash });

            var barePrivateLocker = new ContainerSnapshot(
                inventoryId: 31,
                worldObjectId: 301,
                label: "private",
                capacity: 20,
                isPrivate: ContainerFilter.IsPrivateLabel("private"),
                isBusyByOtherPlayer: false,
                distanceMeters: 2f,
                itemGroupHashes: new[] { IronHash });

            DepositPlanResult plan = DepositPlanner.Plan(
                backpack,
                new[] { bracketPrivateLocker, barePrivateLocker },
                QuickDepositPolicy.Default);

            Assert.That(plan.DepositedCount, Is.EqualTo(0));
            Assert.That(plan.BlockedByFull, Is.Empty);
            Assert.That(plan.BlockedByBusy, Is.Empty);
            Assert.That(plan.UnmatchedCount, Is.EqualTo(1));
        }

        [Test]
        public void BusyLocker_DistinguishedFromFullLocker()
        {
            var backpack = new List<BackpackItemSnapshot>
            {
                MakeItem(1, IronHash, "Iron"),
                MakeItem(2, TitaniumHash, "Titanium")
            };

            var busyIronWithSpace = new ContainerSnapshot(1, 10, "Iron", 10, false, true, 3f, new[] { IronHash });
            var busyTitaniumFull = new ContainerSnapshot(2, 11, "Titanium", 1, false, true, 3f, new[] { TitaniumHash });

            DepositPlanResult plan = DepositPlanner.Plan(
                backpack,
                new[] { busyIronWithSpace, busyTitaniumFull },
                QuickDepositPolicy.Default);

            Assert.That(plan.DepositedCount, Is.EqualTo(0));
            Assert.That(plan.BlockedByBusy.Count, Is.EqualTo(1));
            Assert.That(plan.BlockedByBusy[0].DisplayName, Is.EqualTo("Iron"));
            Assert.That(plan.BlockedByFull.Count, Is.EqualTo(1));
            Assert.That(plan.BlockedByFull[0].DisplayName, Is.EqualTo("Titanium"));
        }

        [Test]
        public void NearestFirstOrder_FillsClosestLockerBeforeFartherLocker()
        {
            var backpack = new List<BackpackItemSnapshot>
            {
                MakeItem(1, IronHash, "Iron"),
                MakeItem(2, IronHash, "Iron"),
                MakeItem(3, IronHash, "Iron")
            };

            var farLocker = new ContainerSnapshot(2, 20, "Far", 10, false, false, 8f, new[] { IronHash });
            var nearLocker = new ContainerSnapshot(1, 10, "Near", 3, false, false, 3f, new[] { IronHash });

            DepositPlanResult plan = DepositPlanner.Plan(
                backpack,
                new[] { farLocker, nearLocker },
                QuickDepositPolicy.Default);

            Assert.That(plan.DepositedCount, Is.EqualTo(3));
            Assert.That(plan.DestinationCount, Is.EqualTo(2));
            Assert.That(plan.Transfers[0].TargetInventoryId, Is.EqualTo(1));
            Assert.That(plan.Transfers[1].TargetInventoryId, Is.EqualTo(1));
            Assert.That(plan.Transfers[2].TargetInventoryId, Is.EqualTo(2));
        }

        [Test]
        public void HostPolicyClamping_GuestCanShortenReachButCannotExceedHostMax()
        {
            var hostPolicy = new QuickDepositPolicy(true, 10f, 0, true, 1);

            Assert.That(DepositPlanner.ResolveEffectiveReach(hostPolicy, 4f), Is.EqualTo(4f));
            Assert.That(DepositPlanner.ResolveEffectiveReach(hostPolicy, 25f), Is.EqualTo(10f));
            Assert.That(DepositPlanner.ResolveEffectiveReach(hostPolicy, float.NaN), Is.EqualTo(10f));

            var backpack = new List<BackpackItemSnapshot> { MakeItem(1, IronHash, "Iron") };
            var lockerAt7m = new ContainerSnapshot(1, 10, "Iron", 10, false, false, 7f, new[] { IronHash });

            DepositPlanResult shortened = DepositPlanner.Plan(
                backpack,
                new[] { lockerAt7m },
                hostPolicy,
                new QuickDepositRequestOptions(requestedReachMeters: 5f, keepPerConsumableKind: 1));

            Assert.That(shortened.DepositedCount, Is.EqualTo(0));
            Assert.That(shortened.UnmatchedCount, Is.EqualTo(1));
        }

        [Test]
        public void TransferLimit_CapsItemsPerOperation()
        {
            List<BackpackItemSnapshot> backpack = Enumerable.Range(1, 6)
                .Select(id => MakeItem(id, IronHash, "Iron"))
                .ToList();

            var locker = new ContainerSnapshot(1, 10, "Iron", 20, false, false, 2f, new[] { IronHash });
            var policy = new QuickDepositPolicy(true, 10f, maxItemsPerTransfer: 4, requireLineOfSight: true, defaultKeepPerConsumableKind: 1);

            DepositPlanResult plan = DepositPlanner.Plan(backpack, new[] { locker }, policy);

            Assert.That(plan.DepositedCount, Is.EqualTo(4));
            Assert.That(plan.TransferLimitSkippedCount, Is.EqualTo(2));
        }

        private static BackpackItemSnapshot MakeItem(
            int woId,
            int groupHash,
            string name,
            bool isLocked = false,
            bool isProtected = false,
            ConsumableReserveKind consumable = ConsumableReserveKind.None)
        {
            return new BackpackItemSnapshot(woId, groupHash, name, name, isLocked, isProtected, consumable);
        }
    }
}

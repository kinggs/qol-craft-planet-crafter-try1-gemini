using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using QolCraftPlanetCrafter.Logic;

namespace QolCraftPlanetCrafter.Tests
{
    [TestFixture]
    public sealed class BidirectionalLogisticsTests
    {
        private const int IronHash = 1001;
        private const int WaterHash = 2001;
        private const int OxygenHash = 2002;
        private const int EggplantHash = 2010;
        private const int BeansHash = 2011;
        private const int HighQualityFoodHash = 2012;

        [Test]
        public void QualityHierarchy_KeepsBestFoodAndDepositsLowerQualityExtras()
        {
            var backpack = new List<BackpackItemSnapshot>
            {
                new BackpackItemSnapshot(1, EggplantHash, "FoodEggplant", "Eggplant", false, false, ConsumableReserveKind.Eatable, qualityScore: 25),
                new BackpackItemSnapshot(2, HighQualityFoodHash, "FoodHQ", "High Quality Food", false, false, ConsumableReserveKind.Eatable, qualityScore: 90),
                new BackpackItemSnapshot(3, BeansHash, "FoodBeans", "Beans", false, false, ConsumableReserveKind.Eatable, qualityScore: 60)
            };

            var foodLocker = new ContainerSnapshot(
                inventoryId: 10,
                worldObjectId: 100,
                label: "Food",
                capacity: 20,
                isPrivate: false,
                isBusyByOtherPlayer: false,
                distanceMeters: 4f,
                itemGroupHashes: new[] { EggplantHash, BeansHash, HighQualityFoodHash });

            var options = new QuickDepositRequestOptions(
                requestedReachMeters: 20f,
                keepPerConsumableKind: 1,
                restockEnabled: true,
                pullFromProducers: true,
                consumableTargets: new ConsumableTargetStock(water: 0, oxygen: 0, food: 1, purify: 0));

            DepositPlanResult plan = DepositPlanner.Plan(backpack, new[] { foodLocker }, QuickDepositPolicy.Default, options, backpackCapacity: 20);

            Assert.That(plan.ProtectedCount, Is.EqualTo(1));
            Assert.That(plan.DepositedCount, Is.EqualTo(2));
            // Must keep High Quality Food (id=2, score=90) and deposit Eggplant (id=1) + Beans (id=3).
            Assert.That(plan.Transfers.Select(t => t.WorldObjectId), Is.EquivalentTo(new[] { 1, 3 }));
            Assert.That(plan.RestockedCount, Is.EqualTo(0));
            Assert.That(plan.Shortfalls, Is.Empty);
        }

        [Test]
        public void QualityHierarchy_RestocksHighestQualityFoodFirst()
        {
            var backpack = new List<BackpackItemSnapshot>(); // empty backpack

            var nearEggplantLocker = new ContainerSnapshot(
                inventoryId: 10,
                worldObjectId: 100,
                label: "Near Food",
                capacity: 20,
                isPrivate: false,
                isBusyByOtherPlayer: false,
                distanceMeters: 2f,
                itemGroupHashes: null,
                role: ContainerRole.CommunalStorage,
                items: new[]
                {
                    new ContainerItemSnapshot(101, EggplantHash, "Eggplant", false, ConsumableReserveKind.Eatable, qualityScore: 25)
                });

            var farHqFoodLocker = new ContainerSnapshot(
                inventoryId: 11,
                worldObjectId: 110,
                label: "Kitchen",
                capacity: 20,
                isPrivate: false,
                isBusyByOtherPlayer: false,
                distanceMeters: 15f,
                itemGroupHashes: null,
                role: ContainerRole.CommunalStorage,
                items: new[]
                {
                    new ContainerItemSnapshot(111, BeansHash, "Beans", false, ConsumableReserveKind.Eatable, qualityScore: 60),
                    new ContainerItemSnapshot(112, HighQualityFoodHash, "High Quality Food", false, ConsumableReserveKind.Eatable, qualityScore: 90)
                });

            var options = new QuickDepositRequestOptions(
                requestedReachMeters: 20f,
                keepPerConsumableKind: 1,
                restockEnabled: true,
                pullFromProducers: true,
                consumableTargets: new ConsumableTargetStock(water: 0, oxygen: 0, food: 2, purify: 0));

            DepositPlanResult plan = DepositPlanner.Plan(
                backpack,
                new[] { nearEggplantLocker, farHqFoodLocker },
                QuickDepositPolicy.Default,
                options,
                backpackCapacity: 20);

            Assert.That(plan.RestockedCount, Is.EqualTo(2));
            Assert.That(plan.RestockTransfers[0].WorldObjectId, Is.EqualTo(112)); // High Quality Food (90) first
            Assert.That(plan.RestockTransfers[1].WorldObjectId, Is.EqualTo(111)); // Beans (60) second
            Assert.That(plan.Shortfalls, Is.Empty);
        }

        [Test]
        public void AsymmetricProducerPull_NeverDepositsIntoWaterCollector_PrefersPullingFromProducer()
        {
            var backpack = new List<BackpackItemSnapshot>
            {
                new BackpackItemSnapshot(1, WaterHash, "WaterBottle1", "Water Bottle", false, false, ConsumableReserveKind.Drinkable, qualityScore: 50),
                new BackpackItemSnapshot(2, WaterHash, "WaterBottle1", "Water Bottle", false, false, ConsumableReserveKind.Drinkable, qualityScore: 50)
            };

            var waterCollector = new ContainerSnapshot(
                inventoryId: 20,
                worldObjectId: 200,
                label: "Water Collector",
                capacity: 8,
                isPrivate: false,
                isBusyByOtherPlayer: false,
                distanceMeters: 14f,
                itemGroupHashes: null,
                role: ContainerRole.ProducerOutput,
                items: new[]
                {
                    new ContainerItemSnapshot(201, WaterHash, "Water Bottle", false, ConsumableReserveKind.Drinkable, qualityScore: 50)
                });

            var optionsDeposit = new QuickDepositRequestOptions(
                requestedReachMeters: 20f,
                keepPerConsumableKind: 1,
                restockEnabled: true,
                pullFromProducers: true,
                consumableTargets: new ConsumableTargetStock(water: 1, oxygen: 0, food: 0, purify: 0));

            // Extra Water in backpack must NEVER be pushed into the Water Collector!
            DepositPlanResult depositPlan = DepositPlanner.Plan(
                backpack,
                new[] { waterCollector },
                QuickDepositPolicy.Default,
                optionsDeposit,
                backpackCapacity: 20);

            Assert.That(depositPlan.DepositedCount, Is.EqualTo(0));
            Assert.That(depositPlan.UnmatchedCount, Is.EqualTo(1));

            // When backpack needs Water, prefer draining ProducerOutput (Water Collector at 14m)
            // before taking from a CommunalStorage locker (at 5m) of equal quality so the collector stays unblocked!
            var waterLocker = new ContainerSnapshot(
                inventoryId: 21,
                worldObjectId: 210,
                label: "Water Locker",
                capacity: 20,
                isPrivate: false,
                isBusyByOtherPlayer: false,
                distanceMeters: 5f,
                itemGroupHashes: null,
                role: ContainerRole.CommunalStorage,
                items: new[]
                {
                    new ContainerItemSnapshot(211, WaterHash, "Water Bottle", false, ConsumableReserveKind.Drinkable, qualityScore: 50)
                });

            DepositPlanResult restockPlan = DepositPlanner.Plan(
                new List<BackpackItemSnapshot>(),
                new[] { waterLocker, waterCollector },
                QuickDepositPolicy.Default,
                optionsDeposit,
                backpackCapacity: 20);

            Assert.That(restockPlan.RestockedCount, Is.EqualTo(1));
            Assert.That(restockPlan.RestockTransfers[0].SourceInventoryId, Is.EqualTo(20)); // Water Collector!
            Assert.That(restockPlan.RestockTransfers[0].SourceRole, Is.EqualTo(ContainerRole.ProducerOutput));
            Assert.That(restockPlan.RestockTransfers[0].WorldObjectId, Is.EqualTo(201));

            // When PullFromProducers is disabled, falls back to communal water locker.
            var optionsNoProducers = new QuickDepositRequestOptions(
                requestedReachMeters: 20f,
                keepPerConsumableKind: 1,
                restockEnabled: true,
                pullFromProducers: false,
                consumableTargets: new ConsumableTargetStock(water: 1, oxygen: 0, food: 0, purify: 0));

            DepositPlanResult lockerOnlyPlan = DepositPlanner.Plan(
                new List<BackpackItemSnapshot>(),
                new[] { waterLocker, waterCollector },
                QuickDepositPolicy.Default,
                optionsNoProducers,
                backpackCapacity: 20);

            Assert.That(lockerOnlyPlan.RestockedCount, Is.EqualTo(1));
            Assert.That(lockerOnlyPlan.RestockTransfers[0].SourceInventoryId, Is.EqualTo(21));
        }

        [Test]
        public void Phase1DepositFreesSlotsForPhase2Restock_AndRespectsBackpackCapacity()
        {
            // Backpack capacity = 2, currently completely full with 2 Iron.
            var backpack = new List<BackpackItemSnapshot>
            {
                new BackpackItemSnapshot(1, IronHash, "Iron", "Iron", false, false, ConsumableReserveKind.None),
                new BackpackItemSnapshot(2, IronHash, "Iron", "Iron", false, false, ConsumableReserveKind.None)
            };

            // Iron locker has only 1 free slot -> Phase 1 deposits 1 Iron, freeing 1 backpack slot!
            var ironLocker = new ContainerSnapshot(
                inventoryId: 10,
                worldObjectId: 100,
                label: "Iron",
                capacity: 2,
                isPrivate: false,
                isBusyByOtherPlayer: false,
                distanceMeters: 4f,
                itemGroupHashes: new[] { IronHash });

            // Supplies locker has both Water and Oxygen.
            var suppliesLocker = new ContainerSnapshot(
                inventoryId: 11,
                worldObjectId: 110,
                label: "Supplies",
                capacity: 10,
                isPrivate: false,
                isBusyByOtherPlayer: false,
                distanceMeters: 5f,
                itemGroupHashes: null,
                role: ContainerRole.CommunalStorage,
                items: new[]
                {
                    new ContainerItemSnapshot(111, WaterHash, "Water Bottle", false, ConsumableReserveKind.Drinkable, qualityScore: 50),
                    new ContainerItemSnapshot(112, OxygenHash, "Oxygen Capsule", false, ConsumableReserveKind.Breathable, qualityScore: 150)
                });

            var options = new QuickDepositRequestOptions(
                requestedReachMeters: 20f,
                keepPerConsumableKind: 1,
                restockEnabled: true,
                pullFromProducers: true,
                consumableTargets: new ConsumableTargetStock(water: 1, oxygen: 1, food: 0, purify: 0));

            DepositPlanResult plan = DepositPlanner.Plan(
                backpack,
                new[] { ironLocker, suppliesLocker },
                QuickDepositPolicy.Default,
                options,
                backpackCapacity: 2);

            Assert.That(plan.DepositedCount, Is.EqualTo(1));
            Assert.That(plan.BlockedByFull.Sum(b => b.Count), Is.EqualTo(1));
            Assert.That(plan.RestockedCount, Is.EqualTo(1)); // Water fits into the 1 freed slot
            Assert.That(plan.RestockTransfers[0].WorldObjectId, Is.EqualTo(111));
            Assert.That(plan.BackpackFullForRestockCount, Is.EqualTo(1)); // Oxygen could not fit
            Assert.That(plan.Shortfalls, Is.Empty);
        }

        [Test]
        public void AltClickLock_PreventsDepositAndCountsTowardConsumableStock()
        {
            var backpack = new List<BackpackItemSnapshot>
            {
                new BackpackItemSnapshot(1, IronHash, "Iron", "Iron", false, false, ConsumableReserveKind.None),
                new BackpackItemSnapshot(2, IronHash, "Iron", "Iron", false, false, ConsumableReserveKind.None),
                new BackpackItemSnapshot(3, WaterHash, "WaterBottle1", "Water Bottle", false, false, ConsumableReserveKind.Drinkable, qualityScore: 50)
            };

            var ironLocker = new ContainerSnapshot(10, 100, "Iron", 20, false, false, 3f, new[] { IronHash });
            var waterLocker = new ContainerSnapshot(
                11,
                110,
                "Water",
                20,
                false,
                false,
                3f,
                null,
                ContainerRole.CommunalStorage,
                new[] { new ContainerItemSnapshot(111, WaterHash, "Water Bottle", false, ConsumableReserveKind.Drinkable, qualityScore: 50) });

            var options = new QuickDepositRequestOptions(
                requestedReachMeters: 20f,
                keepPerConsumableKind: 1,
                restockEnabled: true,
                pullFromProducers: true,
                consumableTargets: new ConsumableTargetStock(water: 1, oxygen: 0, food: 0, purify: 0),
                lockedWorldObjectIds: new[] { 1, 3 }); // Lock Iron #1 and Water #3

            DepositPlanResult plan = DepositPlanner.Plan(
                backpack,
                new[] { ironLocker, waterLocker },
                QuickDepositPolicy.Default,
                options,
                backpackCapacity: 20);

            Assert.That(plan.DepositedCount, Is.EqualTo(1));
            Assert.That(plan.Transfers[0].WorldObjectId, Is.EqualTo(2)); // Only unlocked Iron #2 deposited
            Assert.That(plan.ProtectedCount, Is.EqualTo(2)); // Locked Iron #1 + locked Water #3
            Assert.That(plan.RestockedCount, Is.EqualTo(0)); // Locked Water #3 already satisfies target Water=1
        }

        [Test]
        public void PrivateAndBusyLockers_NeverSupplyRestock_ReportsShortfall()
        {
            var privateLocker = new ContainerSnapshot(
                10,
                100,
                "private",
                20,
                isPrivate: true,
                isBusyByOtherPlayer: false,
                distanceMeters: 2f,
                itemGroupHashes: null,
                role: ContainerRole.CommunalStorage,
                items: new[] { new ContainerItemSnapshot(101, WaterHash, "Water Bottle", false, ConsumableReserveKind.Drinkable, 50) });

            var busyLocker = new ContainerSnapshot(
                11,
                110,
                "Busy Water",
                20,
                isPrivate: false,
                isBusyByOtherPlayer: true,
                distanceMeters: 2f,
                itemGroupHashes: null,
                role: ContainerRole.CommunalStorage,
                items: new[] { new ContainerItemSnapshot(111, WaterHash, "Water Bottle", false, ConsumableReserveKind.Drinkable, 50) });

            var options = new QuickDepositRequestOptions(
                requestedReachMeters: 20f,
                keepPerConsumableKind: 1,
                restockEnabled: true,
                pullFromProducers: true,
                consumableTargets: new ConsumableTargetStock(water: 2, oxygen: 0, food: 0, purify: 0));

            DepositPlanResult plan = DepositPlanner.Plan(
                new List<BackpackItemSnapshot>(),
                new[] { privateLocker, busyLocker },
                QuickDepositPolicy.Default,
                options,
                backpackCapacity: 20);

            Assert.That(plan.RestockedCount, Is.EqualTo(0));
            Assert.That(plan.Shortfalls.Count, Is.EqualTo(1));
            Assert.That(plan.Shortfalls[0].DisplayName, Is.EqualTo("Water"));
            Assert.That(plan.Shortfalls[0].Count, Is.EqualTo(2));
        }

        [Test]
        public void ReachDefaultIs20m_AndAllowsUpTo100m()
        {
            Assert.That(QuickDepositPolicy.Default.MaxReachMeters, Is.EqualTo(20f));
            Assert.That(QuickDepositPolicy.ClampReach(75f), Is.EqualTo(75f));
            Assert.That(QuickDepositPolicy.ClampReach(100f), Is.EqualTo(100f));
            Assert.That(QuickDepositPolicy.ClampReach(250f), Is.EqualTo(100f));
        }

        [Test]
        public void ItemLockSet_TogglesSerializesAndPrunesCleanly()
        {
            var set = new ItemLockSet();
            Assert.That(set.Toggle(105), Is.True);
            Assert.That(set.Toggle(42), Is.True);
            Assert.That(set.IsLocked(105), Is.True);
            Assert.That(set.Toggle(105), Is.False);
            Assert.That(set.IsLocked(105), Is.False);

            set.SetLocked(300, true);
            string serialized = set.Serialize();

            var reloaded = new ItemLockSet();
            reloaded.LoadFromText(serialized);
            Assert.That(reloaded.SnapshotSorted(), Is.EqualTo(new[] { 42, 300 }));

            int pruned = reloaded.PruneToExisting(new[] { 300, 999 });
            Assert.That(pruned, Is.EqualTo(1));
            Assert.That(reloaded.SnapshotSorted(), Is.EqualTo(new[] { 300 }));
        }
    }
}

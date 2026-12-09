using NUnit.Framework;
using QolCraftPlanetCrafter.Logic;

namespace QolCraftPlanetCrafter.Tests
{
    [TestFixture]
    public sealed class DepositFeedbackFormatterTests
    {
        [Test]
        public void FormatsPartialDepositWithFullRemainder()
        {
            string text = DepositFeedbackFormatter.FormatOutcome(
                depositedCount: 7,
                destinationCount: 1,
                blockedByFull: new[] { new ItemBlockCount(1, "Iron", 3) },
                blockedByBusy: null,
                unmatchedCount: 0,
                protectedCount: 0);

            Assert.That(text, Is.EqualTo("Deposited 7 items into 1 locker (full: Iron x3)"));
        }

        [Test]
        public void FormatsCleanMultiLockerDeposit()
        {
            string text = DepositFeedbackFormatter.FormatOutcome(
                depositedCount: 12,
                destinationCount: 3,
                blockedByFull: null,
                blockedByBusy: null,
                unmatchedCount: 2,
                protectedCount: 3);

            Assert.That(text, Is.EqualTo("Deposited 12 items into 3 lockers"));
        }

        [Test]
        public void FormatsBusyLockersDistinctFromFullLockers()
        {
            string busyOnly = DepositFeedbackFormatter.FormatOutcome(
                0,
                0,
                null,
                new[] { new ItemBlockCount(1, "Iron", 4) },
                0,
                0);

            string fullOnly = DepositFeedbackFormatter.FormatOutcome(
                0,
                0,
                new[] { new ItemBlockCount(1, "Iron", 4) },
                null,
                0,
                0);

            Assert.That(busyOnly, Is.EqualTo("Matching lockers busy: Iron x4"));
            Assert.That(fullOnly, Is.EqualTo("Matching lockers full: Iron x4"));
        }

        [Test]
        public void FormatsNoMatchAndProtectedOnly()
        {
            Assert.That(
                DepositFeedbackFormatter.FormatOutcome(0, 0, null, null, unmatchedCount: 5, protectedCount: 0),
                Is.EqualTo("No matching lockers in reach"));

            Assert.That(
                DepositFeedbackFormatter.FormatOutcome(0, 0, null, null, unmatchedCount: 0, protectedCount: 3),
                Is.EqualTo("Only protected items in backpack"));
        }

        [Test]
        public void FormatsBidirectionalDepositRestockAndShortfalls()
        {
            string combined = DepositFeedbackFormatter.FormatOutcome(
                depositedCount: 6,
                destinationCount: 2,
                blockedByFull: new[] { new ItemBlockCount(1, "Iron", 2) },
                blockedByBusy: null,
                unmatchedCount: 0,
                protectedCount: 1,
                restockedCount: 2,
                restockedItems: new[]
                {
                    new ItemBlockCount(10, "Water Bottle", 1),
                    new ItemBlockCount(11, "High Quality Food", 1)
                },
                shortfalls: new[] { new ItemBlockCount(-2, "Oxygen", 1) },
                backpackFullForRestockCount: 0);

            Assert.That(
                combined,
                Is.EqualTo("Deposited 6 items into 2 lockers; restocked Water Bottle x1, High Quality Food x1 (full: Iron x2; low stock: Oxygen x1)"));

            string restockOnly = DepositFeedbackFormatter.FormatOutcome(
                depositedCount: 0,
                destinationCount: 0,
                blockedByFull: null,
                blockedByBusy: null,
                unmatchedCount: 0,
                protectedCount: 0,
                restockedCount: 1,
                restockedItems: new[] { new ItemBlockCount(10, "Water Bottle", 1) });

            Assert.That(restockOnly, Is.EqualTo("Restocked Water Bottle x1"));

            string lowStockOnly = DepositFeedbackFormatter.FormatOutcome(
                depositedCount: 0,
                destinationCount: 0,
                blockedByFull: null,
                blockedByBusy: null,
                unmatchedCount: 0,
                protectedCount: 0,
                shortfalls: new[] { new ItemBlockCount(-1, "Water", 1) });

            Assert.That(lowStockOnly, Is.EqualTo("Low stock nearby: Water x1"));
        }
    }
}

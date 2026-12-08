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
    }
}

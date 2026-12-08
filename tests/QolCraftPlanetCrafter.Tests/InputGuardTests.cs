using NUnit.Framework;
using QolCraftPlanetCrafter.Logic;

namespace QolCraftPlanetCrafter.Tests
{
    [TestFixture]
    public sealed class InputGuardTests
    {
        [Test]
        public void AllowsWorldWhenPlayerCanMove()
        {
            Assert.That(InputGuard.CanTrigger(QuickDepositUiContext.World, canMove: true, canMoveAfterStart: true, isTextInputFocused: false), Is.True);
            Assert.That(InputGuard.CanTrigger(QuickDepositUiContext.World, canMove: false, canMoveAfterStart: true, isTextInputFocused: false), Is.False);
        }

        [Test]
        public void AllowsInventoryOrContainerWhenWorldIsActiveEvenThoughMovementIsBlockedByUi()
        {
            Assert.That(InputGuard.CanTrigger(QuickDepositUiContext.InventoryOrContainer, canMove: false, canMoveAfterStart: true, isTextInputFocused: false), Is.True);
            Assert.That(InputGuard.CanTrigger(QuickDepositUiContext.InventoryOrContainer, canMove: false, canMoveAfterStart: false, isTextInputFocused: false), Is.False);
        }

        [Test]
        public void BlocksChatPauseRenameAndFocusedTextInputs()
        {
            Assert.That(InputGuard.CanTrigger(QuickDepositUiContext.BlockedUi, canMove: true, canMoveAfterStart: true, isTextInputFocused: false), Is.False);
            Assert.That(InputGuard.CanTrigger(QuickDepositUiContext.InventoryOrContainer, canMove: false, canMoveAfterStart: true, isTextInputFocused: true), Is.False);
            Assert.That(InputGuard.CanTrigger(QuickDepositUiContext.World, canMove: true, canMoveAfterStart: true, isTextInputFocused: true), Is.False);
        }
    }
}

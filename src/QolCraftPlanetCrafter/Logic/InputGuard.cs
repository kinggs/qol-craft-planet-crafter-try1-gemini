namespace QolCraftPlanetCrafter.Logic
{
    public enum QuickDepositUiContext
    {
        World = 0,
        InventoryOrContainer = 1,
        BlockedUi = 2
    }

    public static class InputGuard
    {
        public static bool CanTrigger(
            QuickDepositUiContext uiContext,
            bool canMove,
            bool canMoveAfterStart,
            bool isTextInputFocused)
        {
            if (isTextInputFocused)
            {
                return false;
            }

            switch (uiContext)
            {
                case QuickDepositUiContext.World:
                    return canMove;
                case QuickDepositUiContext.InventoryOrContainer:
                    return canMoveAfterStart;
                default:
                    return false;
            }
        }
    }
}

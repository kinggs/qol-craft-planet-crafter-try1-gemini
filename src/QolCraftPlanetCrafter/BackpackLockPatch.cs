using System;
using System.Reflection;
using HarmonyLib;
using SpaceCraft;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace QolCraftPlanetCrafter
{
    [HarmonyPatch(typeof(InventoryDisplayer))]
    internal static class InventoryDisplayerAltClickLockPatch
    {
        private static readonly FieldInfo InventoryField =
            AccessTools.Field(typeof(InventoryDisplayer), "_inventory");

        [HarmonyPrefix]
        [HarmonyPatch("OnImageClicked")]
        private static bool PrefixOnImageClicked(InventoryDisplayer __instance, EventTriggerCallbackData eventTriggerCallbackData)
        {
            if (__instance == null || eventTriggerCallbackData == null || eventTriggerCallbackData.worldObject == null)
            {
                return true;
            }

            if (eventTriggerCallbackData.pointerEventData == null
                || eventTriggerCallbackData.pointerEventData.button != PointerEventData.InputButton.Left)
            {
                return true;
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard == null || (!keyboard.leftAltKey.isPressed && !keyboard.rightAltKey.isPressed))
            {
                return true;
            }

            Inventory displayedInventory = InventoryField != null
                ? InventoryField.GetValue(__instance) as Inventory
                : null;
            if (!IsLocalPlayerBackpack(displayedInventory))
            {
                return true;
            }

            WorldObject wo = eventTriggerCallbackData.worldObject;
            if (wo.GetIsLockedInInventory())
            {
                return true;
            }

            bool nowLocked = ItemLockStore.Toggle(wo.GetId());
            string itemName = SafeDisplayName(wo);

            __instance.TrueRefreshContent();
            QuickDepositController.ShowToast(
                nowLocked
                    ? $"Locked {itemName} (kept on Quick Deposit)"
                    : $"Unlocked {itemName}");

            if (Plugin.Settings != null && Plugin.Settings.DebugLogging.Value)
            {
                Plugin.Log.LogInfo($"[ItemLock] {(nowLocked ? "Locked" : "Unlocked")} woId={wo.GetId()} ({itemName}).");
            }

            // Consume click so Alt+Click does not transfer the item into an open locker.
            return false;
        }

        internal static bool IsLocalPlayerBackpack(Inventory inventory)
        {
            if (inventory == null)
            {
                return false;
            }

            PlayersManager playersManager = Managers.GetManager<PlayersManager>();
            PlayerMainController activePlayer = playersManager != null ? playersManager.GetActivePlayerController() : null;
            Inventory backpack = activePlayer != null && activePlayer.GetPlayerBackpack() != null
                ? activePlayer.GetPlayerBackpack().GetInventory()
                : null;
            return backpack != null && ReferenceEquals(backpack, inventory);
        }

        private static string SafeDisplayName(WorldObject wo)
        {
            try
            {
                Group group = wo.GetGroup();
                return group != null ? Readable.GetGroupName(group) : "Item";
            }
            catch (Exception)
            {
                return wo.GetGroup() != null ? wo.GetGroup().GetId() : "Item";
            }
        }
    }

    [HarmonyPatch(typeof(InventoryBlock))]
    internal static class InventoryBlockLockVisualPatch
    {
        private static readonly FieldInfo DisplayerInventoryField =
            AccessTools.Field(typeof(InventoryDisplayer), "_inventory");

        private static readonly Color PinnedLockTint = new Color(1.0f, 0.85f, 0.25f, 0.95f);

        [HarmonyPostfix]
        [HarmonyPatch(nameof(InventoryBlock.SetDisplay))]
        private static void PostfixSetDisplay(InventoryBlock __instance, WorldObject _worldObject)
        {
            if (__instance == null || _worldObject == null || __instance.lockedImage == null)
            {
                return;
            }

            if (_worldObject.GetIsLockedInInventory())
            {
                ResetLockImageColor(__instance.lockedImage);
                return;
            }

            InventoryDisplayer displayer = __instance.GetComponentInParent<InventoryDisplayer>();
            Inventory inv = displayer != null && DisplayerInventoryField != null
                ? DisplayerInventoryField.GetValue(displayer) as Inventory
                : null;

            if (!InventoryDisplayerAltClickLockPatch.IsLocalPlayerBackpack(inv))
            {
                ResetLockImageColor(__instance.lockedImage);
                return;
            }

            if (ItemLockStore.IsLocked(_worldObject.GetId()))
            {
                // Keep item icon at full brightness (still usable/consumable), and show a
                // crisp gold-tinted native lock badge so pinned items stand out from vanilla locks.
                __instance.lockedImage.SetActive(true);
                SetLockImageColor(__instance.lockedImage, PinnedLockTint);
                if (__instance.groupImage != null)
                {
                    __instance.groupImage.color = Color.white;
                }
            }
            else
            {
                ResetLockImageColor(__instance.lockedImage);
            }
        }

        private static void SetLockImageColor(GameObject lockGo, Color color)
        {
            Image[] images = lockGo.GetComponentsInChildren<Image>(includeInactive: true);
            for (int i = 0; i < images.Length; i++)
            {
                if (images[i] != null)
                {
                    images[i].color = color;
                }
            }
        }

        private static void ResetLockImageColor(GameObject lockGo)
        {
            SetLockImageColor(lockGo, Color.white);
        }
    }
}

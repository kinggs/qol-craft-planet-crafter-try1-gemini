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
        private const string OverlayObjectName = "QolCraftLockOverlay";

        private static readonly FieldInfo DisplayerInventoryField =
            AccessTools.Field(typeof(InventoryDisplayer), "_inventory");

        private static readonly FieldInfo BlockWorldObjectField =
            AccessTools.Field(typeof(InventoryBlock), "worldObject");

        private static readonly Color PinnedGoldColor = new Color(1.0f, 0.85f, 0.25f, 0.98f);
        private static readonly Color BadgeBackingColor = new Color(0.05f, 0.08f, 0.12f, 0.78f);

        // NOTE: InventoryDisplayer calls SetDisplay() BEFORE gameObject.SetActive(true), so Unity
        // fires InventoryBlock.Start() a second time on frame 1 (which calls lockedImage.SetActive(false)).
        // Using our own dedicated overlay child AND patching both SetDisplay and Start ensures the
        // gold lock indicator never gets cleared on frame 1.
        [HarmonyPostfix]
        [HarmonyPatch(nameof(InventoryBlock.SetDisplay))]
        private static void PostfixSetDisplay(InventoryBlock __instance, WorldObject _worldObject)
        {
            ApplyLockVisual(__instance, _worldObject);
        }

        [HarmonyPostfix]
        [HarmonyPatch("Start")]
        private static void PostfixStart(InventoryBlock __instance)
        {
            if (__instance == null || BlockWorldObjectField == null)
            {
                return;
            }

            WorldObject wo = BlockWorldObjectField.GetValue(__instance) as WorldObject;
            ApplyLockVisual(__instance, wo);
        }

        private static void ApplyLockVisual(InventoryBlock block, WorldObject wo)
        {
            if (block == null)
            {
                return;
            }

            bool shouldShowPinned = false;
            if (wo != null && !wo.GetIsLockedInInventory() && ItemLockStore.IsLocked(wo.GetId()))
            {
                InventoryDisplayer displayer = block.GetComponentInParent<InventoryDisplayer>();
                Inventory inv = displayer != null && DisplayerInventoryField != null
                    ? DisplayerInventoryField.GetValue(displayer) as Inventory
                    : null;
                shouldShowPinned = InventoryDisplayerAltClickLockPatch.IsLocalPlayerBackpack(inv);
            }

            Transform existingOverlay = block.transform.Find(OverlayObjectName);
            if (!shouldShowPinned)
            {
                if (existingOverlay != null)
                {
                    existingOverlay.gameObject.SetActive(false);
                }

                return;
            }

            GameObject overlayGo = existingOverlay != null
                ? existingOverlay.gameObject
                : CreateOverlay(block);

            overlayGo.SetActive(true);
            overlayGo.transform.SetAsLastSibling();

            // Keep item icon at full brightness so pinned items stay clearly usable/eatable.
            if (block.groupImage != null)
            {
                block.groupImage.color = Color.white;
            }
        }

        private static GameObject CreateOverlay(InventoryBlock block)
        {
            var overlay = new GameObject(OverlayObjectName, typeof(RectTransform));
            overlay.transform.SetParent(block.transform, worldPositionStays: false);

            RectTransform rootRect = overlay.GetComponent<RectTransform>();
            rootRect.anchorMin = Vector2.zero;
            rootRect.anchorMax = Vector2.one;
            rootRect.offsetMin = Vector2.zero;
            rootRect.offsetMax = Vector2.zero;

            // Crisp 3px gold frame border around the locked slot (non-raycast-blocking).
            const float thickness = 3f;
            AddBorderStrip(overlay.transform, "BorderTop", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -thickness), Vector2.zero);
            AddBorderStrip(overlay.transform, "BorderBottom", new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, thickness));
            AddBorderStrip(overlay.transform, "BorderLeft", new Vector2(0f, 0f), new Vector2(0f, 1f), Vector2.zero, new Vector2(thickness, 0f));
            AddBorderStrip(overlay.transform, "BorderRight", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-thickness, 0f), Vector2.zero);

            // Top-left dark badge backing + native padlock sprite in gold.
            var badgeBg = new GameObject("BadgeBacking", typeof(RectTransform), typeof(Image));
            badgeBg.transform.SetParent(overlay.transform, worldPositionStays: false);
            RectTransform bgRect = badgeBg.GetComponent<RectTransform>();
            bgRect.anchorMin = new Vector2(0f, 1f);
            bgRect.anchorMax = new Vector2(0f, 1f);
            bgRect.pivot = new Vector2(0f, 1f);
            bgRect.anchoredPosition = new Vector2(4f, -4f);
            bgRect.sizeDelta = new Vector2(24f, 24f);

            Image bgImage = badgeBg.GetComponent<Image>();
            bgImage.color = BadgeBackingColor;
            bgImage.raycastTarget = false;

            Sprite lockSprite = ResolveNativeLockSprite(block);
            var iconGo = new GameObject("LockIcon", typeof(RectTransform), typeof(Image));
            iconGo.transform.SetParent(badgeBg.transform, worldPositionStays: false);
            RectTransform iconRect = iconGo.GetComponent<RectTransform>();
            iconRect.anchorMin = new Vector2(0.12f, 0.12f);
            iconRect.anchorMax = new Vector2(0.88f, 0.88f);
            iconRect.offsetMin = Vector2.zero;
            iconRect.offsetMax = Vector2.zero;

            Image iconImage = iconGo.GetComponent<Image>();
            iconImage.sprite = lockSprite;
            iconImage.preserveAspect = true;
            iconImage.color = PinnedGoldColor;
            iconImage.raycastTarget = false;

            return overlay;
        }

        private static void AddBorderStrip(
            Transform parent,
            string name,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 offsetMin,
            Vector2 offsetMax)
        {
            var strip = new GameObject(name, typeof(RectTransform), typeof(Image));
            strip.transform.SetParent(parent, worldPositionStays: false);

            RectTransform rect = strip.GetComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;

            Image img = strip.GetComponent<Image>();
            img.color = PinnedGoldColor;
            img.raycastTarget = false;
        }

        private static Sprite ResolveNativeLockSprite(InventoryBlock block)
        {
            if (block.lockedImage != null)
            {
                Image img = block.lockedImage.GetComponentInChildren<Image>(includeInactive: true);
                if (img != null && img.sprite != null)
                {
                    return img.sprite;
                }
            }

            if (block.lockBigIcon != null && block.lockBigIcon.sprite != null)
            {
                return block.lockBigIcon.sprite;
            }

            return null;
        }
    }
}

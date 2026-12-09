using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using QolCraftPlanetCrafter.Logic;
using SpaceCraft;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;

namespace QolCraftPlanetCrafter
{
    internal sealed class QuickDepositController : MonoBehaviour
    {
        private uint _localHostOpId = 1;
        private float _lastTriggerTime = -10f;
        private const float TriggerCooldownSeconds = 0.25f;

        private void Update()
        {
            CoopSession.Tick();

            if (Plugin.Settings == null || !Plugin.Settings.Enabled.Value)
            {
                return;
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
            {
                return;
            }

            Key hotkey = Plugin.Settings.ResolveHotkey();
            KeyControl keyControl = keyboard[hotkey];
            if (keyControl == null || !keyControl.wasPressedThisFrame)
            {
                return;
            }

            if (Time.unscaledTime - _lastTriggerTime < TriggerCooldownSeconds)
            {
                return;
            }

            if (!CanTriggerQuickDeposit())
            {
                return;
            }

            _lastTriggerTime = Time.unscaledTime;
            TriggerQuickDeposit();
        }

        private static bool CanTriggerQuickDeposit()
        {
            if (InventoriesHandler.Instance == null || WorldObjectsHandler.Instance == null)
            {
                return false;
            }

            NetworkManager nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsListening)
            {
                return false;
            }

            WindowsHandler windowsHandler = Managers.GetManager<WindowsHandler>();
            QuickDepositUiContext uiContext = QuickDepositUiContext.World;
            if (windowsHandler != null && windowsHandler.GetHasUiOpen())
            {
                DataConfig.UiType openedUi = windowsHandler.GetOpenedUi();
                if (openedUi == DataConfig.UiType.Equipment || openedUi == DataConfig.UiType.Container)
                {
                    uiContext = QuickDepositUiContext.InventoryOrContainer;
                }
                else
                {
                    // Strict allowlist: never fire in Chat, TextInput (locker rename), Pause, Options, Feedback, etc.
                    uiContext = QuickDepositUiContext.BlockedUi;
                }
            }

            PlayersManager playersManager = Managers.GetManager<PlayersManager>();
            PlayerMainController activePlayer = playersManager != null ? playersManager.GetActivePlayerController() : null;
            if (activePlayer == null)
            {
                return false;
            }

            PlayerCanAct canAct = activePlayer.GetPlayerCanAct();
            bool canMove = canAct == null || canAct.GetCanMove();
            bool canMoveAfterStart = canAct == null || canAct.GetCanMoveAfterStart();
            bool isTextInputFocused = IsAnyTextInputFocused();

            return InputGuard.CanTrigger(uiContext, canMove, canMoveAfterStart, isTextInputFocused);
        }

        private static bool IsAnyTextInputFocused()
        {
            EventSystem eventSystem = EventSystem.current;
            if (eventSystem == null || eventSystem.currentSelectedGameObject == null)
            {
                return false;
            }

            GameObject selected = eventSystem.currentSelectedGameObject;
            TMP_InputField tmpInput = selected.GetComponent<TMP_InputField>();
            if (tmpInput != null && tmpInput.isFocused)
            {
                return true;
            }

            InputField legacyInput = selected.GetComponent<InputField>();
            return legacyInput != null && legacyInput.isFocused;
        }

        private static void PruneLocalBackpackLocks()
        {
            PlayersManager playersManager = Managers.GetManager<PlayersManager>();
            PlayerMainController activePlayer = playersManager != null ? playersManager.GetActivePlayerController() : null;
            Inventory backpack = activePlayer != null && activePlayer.GetPlayerBackpack() != null
                ? activePlayer.GetPlayerBackpack().GetInventory()
                : null;
            if (backpack == null)
            {
                return;
            }

            ReadOnlyCollection<WorldObject> items = backpack.GetInsideWorldObjects();
            var ids = new List<int>(items.Count);
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i] != null)
                {
                    ids.Add(items[i].GetId());
                }
            }

            ItemLockStore.PruneToBackpack(ids);
        }

        private void TriggerQuickDeposit()
        {
            NetworkManager nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsListening)
            {
                return;
            }

            PruneLocalBackpackLocks();
            QuickDepositRequestOptions options = Plugin.Settings.BuildLocalRequestOptions(ItemLockStore.SnapshotSorted());

            if (nm.IsServer)
            {
                uint opId = _localHostOpId++;
                QuickDepositPolicy hostPolicy = Plugin.Settings.BuildHostPolicy();
                QuickDepositResponseMessage response = QuickDepositExecutor.ExecuteOnServer(
                    nm.LocalClientId,
                    opId,
                    hostPolicy,
                    options,
                    Plugin.Settings.PrivateLockerTag.Value);

                string summary = DepositFeedbackFormatter.FormatOutcome(
                    response.DepositedCount,
                    response.DestinationCount,
                    response.BlockedByFull,
                    response.BlockedByBusy,
                    response.UnmatchedCount,
                    response.ProtectedCount,
                    response.RestockedCount,
                    response.RestockedItems,
                    response.Shortfalls,
                    response.BackpackFullForRestockCount);

                ShowToast(summary);
                Plugin.Log.LogInfo($"[QuickDeposit] {summary}");
                return;
            }

            CoopSession.RequestQuickDepositAsClient(options);
        }

        public static void ShowToast(string message)
        {
            if (string.IsNullOrWhiteSpace(message))
            {
                return;
            }

            if (Plugin.Settings != null && !Plugin.Settings.ShowToastFeedback.Value)
            {
                return;
            }

            try
            {
                DisplayersHandler displayers = Managers.GetManager<DisplayersHandler>();
                InformationsDisplayer infoDisplayer = displayers != null ? displayers.GetInformationsDisplayer() : null;
                if (infoDisplayer != null)
                {
                    infoDisplayer.AddInformation(4f, message, DataConfig.UiInformationsType.OutInventory, null);
                    return;
                }

                BaseHudHandler hud = Managers.GetManager<BaseHudHandler>();
                if (hud != null)
                {
                    hud.DisplayInfoText(message, 3f, forceDisplay: true);
                }
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning($"Failed to display HUD toast '{message}': {ex.Message}");
            }
        }
    }
}

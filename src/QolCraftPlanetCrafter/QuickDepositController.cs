using System;
using QolCraftPlanetCrafter.Logic;
using SpaceCraft;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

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
            if (windowsHandler != null && windowsHandler.GetHasUiOpen())
            {
                // Strict input hygiene: never fire while Chat, TextInput, Pause, Options, or any UI window is open.
                return false;
            }

            PlayersManager playersManager = Managers.GetManager<PlayersManager>();
            PlayerMainController activePlayer = playersManager != null ? playersManager.GetActivePlayerController() : null;
            if (activePlayer == null)
            {
                return false;
            }

            PlayerCanAct canAct = activePlayer.GetPlayerCanAct();
            if (canAct != null && !canAct.GetCanMove())
            {
                return false;
            }

            return true;
        }

        private void TriggerQuickDeposit()
        {
            NetworkManager nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsListening)
            {
                return;
            }

            QuickDepositRequestOptions options = Plugin.Settings.BuildLocalRequestOptions();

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
                    response.ProtectedCount);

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
                    hud.DisplayInfoText(message, 3f);
                }
            }
            catch (Exception ex)
            {
                Plugin.Log.LogWarning($"Failed to display HUD toast '{message}': {ex.Message}");
            }
        }
    }
}

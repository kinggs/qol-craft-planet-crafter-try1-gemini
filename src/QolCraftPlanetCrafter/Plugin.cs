using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace QolCraftPlanetCrafter
{
    [BepInPlugin(BuildMetadata.PluginGuid, BuildMetadata.PluginName, BuildMetadata.PluginVersion)]
    public sealed class Plugin : BaseUnityPlugin
    {
        internal static ManualLogSource Log { get; private set; }
        internal static ModConfig Settings { get; private set; }

        private Harmony _harmony;
        private GameObject _runnerObject;

        private void Awake()
        {
            Log = Logger;
            Settings = new ModConfig(Config);
            ItemLockStore.Initialize();

            _harmony = new Harmony(BuildMetadata.PluginGuid);
            _harmony.PatchAll(typeof(Plugin).Assembly);

            _runnerObject = new GameObject("QolCraftPlanetCrafterRunner");
            DontDestroyOnLoad(_runnerObject);
            _runnerObject.hideFlags = HideFlags.HideAndDontSave;
            _runnerObject.AddComponent<QuickDepositController>();

            Log.LogInfo(
                $"{BuildMetadata.PluginName} {BuildMetadata.DisplayVersion} loaded "
                + $"(game v{Application.version}, hotkey={Settings.ResolveHotkey()}, "
                + $"hostMaxReach={Settings.HostMaxReachMeters.Value:0.0}m, los={Settings.RequireLineOfSight.Value}, "
                + $"restock={Settings.RestockEnabled.Value}, producers={Settings.PullFromProducers.Value}, "
                + $"targets=W{Settings.TargetWaterStock.Value}/O{Settings.TargetOxygenStock.Value}/F{Settings.TargetFoodStock.Value}/P{Settings.TargetPurifyStock.Value}).");
        }

        private void OnDestroy()
        {
            CoopSession.UnregisterAndReset();
            _harmony?.UnpatchSelf();
            if (_runnerObject != null)
            {
                Destroy(_runnerObject);
                _runnerObject = null;
            }
        }
    }
}

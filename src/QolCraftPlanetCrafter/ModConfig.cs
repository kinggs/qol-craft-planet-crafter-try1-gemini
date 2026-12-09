using System;
using BepInEx.Configuration;
using QolCraftPlanetCrafter.Logic;
using UnityEngine.InputSystem;

namespace QolCraftPlanetCrafter
{
    internal sealed class ModConfig
    {
        private readonly ConfigFile _configFile;
        private Key _cachedHotkey = Key.G;

        public ConfigEntry<bool> Enabled { get; }
        public ConfigEntry<string> QuickDepositKey { get; }
        public ConfigEntry<float> HostMaxReachMeters { get; }
        public ConfigEntry<float> PersonalReachMeters { get; }
        public ConfigEntry<bool> RequireLineOfSight { get; }
        public ConfigEntry<int> KeepPerConsumableKind { get; }
        public ConfigEntry<string> PrivateLockerTag { get; }
        public ConfigEntry<int> MaxItemsPerTransfer { get; }
        public ConfigEntry<bool> ShowToastFeedback { get; }
        public ConfigEntry<bool> DebugLogging { get; }

        public ModConfig(ConfigFile config)
        {
            _configFile = config;

            Enabled = config.Bind(
                "QuickDeposit",
                "Enabled",
                true,
                "Enable Quick Deposit (Tier 1 Vanilla+ QoL). When you are the host, this also controls whether co-op guests may Quick Deposit.");

            QuickDepositKey = config.Bind(
                "QuickDeposit",
                "Hotkey",
                "G",
                "Keyboard key (Unity InputSystem Key name, e.g. G, N, K) to trigger Quick Deposit.");

            HostMaxReachMeters = config.Bind(
                "HostPolicy",
                "MaxReachMeters",
                10f,
                new ConfigDescription(
                    "Maximum reach in meters enforced by the host (matches vanilla extended hover / 3rd-person reach).",
                    new AcceptableValueRange<float>(1f, 50f)));

            PersonalReachMeters = config.Bind(
                "QuickDeposit",
                "PersonalReachMeters",
                10f,
                new ConfigDescription(
                    "Preferred reach in meters. As a guest, you may shorten reach below the host maximum, but never exceed it.",
                    new AcceptableValueRange<float>(1f, 50f)));

            RequireLineOfSight = config.Bind(
                "HostPolicy",
                "RequireLineOfSight",
                false,
                "Optional strictness: when true, the host blocks deposits into lockers behind walls/floors. Default false matches vanilla Auto-Crafter sphere reach.");

            KeepPerConsumableKind = config.Bind(
                "QuickDeposit",
                "KeepPerConsumableKind",
                1,
                new ConfigDescription(
                    "How many items of each consumable kind (water, oxygen, food, purification) to keep protected in your backpack before depositing extras. Set to 0 to deposit all matching consumables.",
                    new AcceptableValueRange<int>(0, 20)));

            PrivateLockerTag = config.Bind(
                "HostPolicy",
                "PrivateLockerTag",
                ContainerFilter.DefaultPrivateTag,
                "Case-insensitive text marker in a locker label that excludes it from communal Quick Deposit (zero custom save data).");

            MaxItemsPerTransfer = config.Bind(
                "HostPolicy",
                "MaxItemsPerTransfer",
                0,
                new ConfigDescription(
                    "Maximum items deposited per Quick Deposit press (0 = unlimited).",
                    new AcceptableValueRange<int>(0, 200)));

            ShowToastFeedback = config.Bind(
                "Feedback",
                "ShowToastFeedback",
                true,
                "Show native HUD notifications summarizing deposited items and full/busy lockers.");

            DebugLogging = config.Bind(
                "Diagnostics",
                "DebugLogging",
                false,
                "Log detailed container scan and transfer diagnostics to BepInEx/LogOutput.log.");

            RefreshCachedHotkey();
            QuickDepositKey.SettingChanged += OnHotkeySettingChanged;
        }

        public void Save()
        {
            _configFile?.Save();
        }

        public QuickDepositPolicy BuildHostPolicy()
        {
            return new QuickDepositPolicy(
                Enabled.Value,
                HostMaxReachMeters.Value,
                MaxItemsPerTransfer.Value,
                RequireLineOfSight.Value,
                KeepPerConsumableKind.Value);
        }

        public QuickDepositRequestOptions BuildLocalRequestOptions()
        {
            return new QuickDepositRequestOptions(
                PersonalReachMeters.Value,
                KeepPerConsumableKind.Value);
        }

        public Key ResolveHotkey()
        {
            return _cachedHotkey;
        }

        private void OnHotkeySettingChanged(object sender, EventArgs args)
        {
            RefreshCachedHotkey();
        }

        private void RefreshCachedHotkey()
        {
            if (Enum.TryParse(QuickDepositKey.Value?.Trim(), ignoreCase: true, out Key parsed) && parsed != Key.None)
            {
                _cachedHotkey = parsed;
            }
            else
            {
                _cachedHotkey = Key.G;
            }
        }
    }
}

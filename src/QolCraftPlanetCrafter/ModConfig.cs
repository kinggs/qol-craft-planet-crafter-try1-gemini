using System;
using System.Collections.Generic;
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
        public ConfigEntry<bool> AllowRestock { get; }
        public ConfigEntry<bool> AllowProducerRestock { get; }
        public ConfigEntry<bool> RestockEnabled { get; }
        public ConfigEntry<bool> PullFromProducers { get; }
        public ConfigEntry<int> TargetWaterStock { get; }
        public ConfigEntry<int> TargetOxygenStock { get; }
        public ConfigEntry<int> TargetFoodStock { get; }
        public ConfigEntry<int> TargetPurifyStock { get; }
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
                "Enable Quick Deposit & Restock (Tier 1 Vanilla+ QoL). When you are the host, this also controls whether co-op guests may run logistics.");

            QuickDepositKey = config.Bind(
                "QuickDeposit",
                "Hotkey",
                "G",
                "Keyboard key (Unity InputSystem Key name, e.g. G, N, K) to trigger Quick Deposit & Restock.");

            HostMaxReachMeters = config.Bind(
                "HostPolicy",
                "MaxReachMeters",
                QuickDepositPolicy.DefaultReachMeters,
                new ConfigDescription(
                    "Maximum reach in meters enforced by the host (default 20m matches vanilla Auto-Crafter sphere reach; configurable up to 100m).",
                    new AcceptableValueRange<float>(QuickDepositPolicy.MinAllowedReachMeters, QuickDepositPolicy.MaxAllowedReachMeters)));

            PersonalReachMeters = config.Bind(
                "QuickDeposit",
                "PersonalReachMeters",
                QuickDepositPolicy.DefaultReachMeters,
                new ConfigDescription(
                    "Preferred reach in meters. As a guest, you may shorten reach below the host maximum, but never exceed it.",
                    new AcceptableValueRange<float>(QuickDepositPolicy.MinAllowedReachMeters, QuickDepositPolicy.MaxAllowedReachMeters)));

            RequireLineOfSight = config.Bind(
                "HostPolicy",
                "RequireLineOfSight",
                false,
                "Optional strictness: when true, the host blocks deposits/restocks through walls/floors. Default false matches vanilla Auto-Crafter sphere reach.");

            AllowRestock = config.Bind(
                "HostPolicy",
                "AllowRestock",
                true,
                "When true, the host allows players to pull consumable shortfalls from nearby containers when pressing the logistics hotkey.");

            AllowProducerRestock = config.Bind(
                "HostPolicy",
                "AllowProducerRestock",
                true,
                "When true, the host allows restocking from output-only producer machines (Water Collectors, Auto-Crafters, Extractors, Beehives). Producers never receive deposits.");

            RestockEnabled = config.Bind(
                "Logistics",
                "RestockEnabled",
                true,
                "When true, pressing the hotkey also pulls missing Water, Oxygen, Food, and Purify consumables from nearby lockers and output producers (highest quality first).");

            PullFromProducers = config.Bind(
                "Logistics",
                "PullFromProducers",
                true,
                "When true, Restock pulls from output-only machines (Water Collectors, Auto-Crafters, Extractors, Beehives) before draining storage lockers of equal quality.");

            TargetWaterStock = config.Bind(
                "Logistics",
                "TargetWaterStock",
                1,
                new ConfigDescription(
                    "Desired number of drinkable Water items to keep/restock in your backpack (0 = deposit all matching Water, no restock).",
                    new AcceptableValueRange<int>(0, 10)));

            TargetOxygenStock = config.Bind(
                "Logistics",
                "TargetOxygenStock",
                1,
                new ConfigDescription(
                    "Desired number of breathable Oxygen capsules to keep/restock in your backpack.",
                    new AcceptableValueRange<int>(0, 10)));

            TargetFoodStock = config.Bind(
                "Logistics",
                "TargetFoodStock",
                1,
                new ConfigDescription(
                    "Desired number of eatable Food items to keep/restock in your backpack (highest food value kept & restocked first).",
                    new AcceptableValueRange<int>(0, 10)));

            TargetPurifyStock = config.Bind(
                "Logistics",
                "TargetPurifyStock",
                0,
                new ConfigDescription(
                    "Desired number of Purify / Detox items to keep/restock in your backpack (default 0 so planets without toxicity never warn of low stock).",
                    new AcceptableValueRange<int>(0, 10)));

            KeepPerConsumableKind = config.Bind(
                "QuickDeposit",
                "KeepPerConsumableKind",
                1,
                new ConfigDescription(
                    "Legacy fallback consumable reserve count (superseded by per-category Target*Stock settings under [Logistics]).",
                    new AcceptableValueRange<int>(0, 20)));

            PrivateLockerTag = config.Bind(
                "HostPolicy",
                "PrivateLockerTag",
                ContainerFilter.DefaultPrivateTag,
                "Case-insensitive text marker in a locker label (with or without brackets, e.g. [private] or private) that excludes it from communal Quick Deposit and Restock.");

            MaxItemsPerTransfer = config.Bind(
                "HostPolicy",
                "MaxItemsPerTransfer",
                0,
                new ConfigDescription(
                    "Maximum total items moved per hotkey press (0 = unlimited).",
                    new AcceptableValueRange<int>(0, 200)));

            ShowToastFeedback = config.Bind(
                "Feedback",
                "ShowToastFeedback",
                true,
                "Show native HUD notifications summarizing deposited/restocked items and full/busy/low-stock status.");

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
                KeepPerConsumableKind.Value,
                AllowRestock.Value,
                AllowProducerRestock.Value);
        }

        public ConsumableTargetStock BuildConsumableTargets()
        {
            return new ConsumableTargetStock(
                TargetWaterStock.Value,
                TargetOxygenStock.Value,
                TargetFoodStock.Value,
                TargetPurifyStock.Value);
        }

        public QuickDepositRequestOptions BuildLocalRequestOptions(IReadOnlyList<int> lockedWorldObjectIds = null)
        {
            return new QuickDepositRequestOptions(
                PersonalReachMeters.Value,
                KeepPerConsumableKind.Value,
                RestockEnabled.Value,
                PullFromProducers.Value,
                BuildConsumableTargets(),
                lockedWorldObjectIds ?? ItemLockStore.SnapshotSorted());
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

using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using QolCraftPlanetCrafter.Logic;

namespace QolCraftPlanetCrafter
{
    internal static class ItemLockStore
    {
        private static readonly object SyncRoot = new object();
        private static readonly ItemLockSet Locks = new ItemLockSet();
        private static string _storePath;
        private static bool _loaded;

        public static void Initialize()
        {
            lock (SyncRoot)
            {
                _storePath = Path.Combine(Paths.ConfigPath, BuildMetadata.PluginGuid + ".locks.txt");
                LoadLockedIdsUnlocked();
            }
        }

        public static bool IsLocked(int worldObjectId)
        {
            lock (SyncRoot)
            {
                EnsureLoadedUnlocked();
                return Locks.IsLocked(worldObjectId);
            }
        }

        public static bool Toggle(int worldObjectId)
        {
            lock (SyncRoot)
            {
                EnsureLoadedUnlocked();
                bool nowLocked = Locks.Toggle(worldObjectId);
                SaveUnlocked();
                return nowLocked;
            }
        }

        public static IReadOnlyList<int> SnapshotSorted()
        {
            lock (SyncRoot)
            {
                EnsureLoadedUnlocked();
                return Locks.SnapshotSorted();
            }
        }

        public static void PruneToBackpack(IEnumerable<int> liveBackpackWorldObjectIds)
        {
            lock (SyncRoot)
            {
                EnsureLoadedUnlocked();
                int removed = Locks.PruneToExisting(liveBackpackWorldObjectIds);
                if (removed > 0)
                {
                    SaveUnlocked();
                }
            }
        }

        private static void EnsureLoadedUnlocked()
        {
            if (!_loaded)
            {
                if (string.IsNullOrEmpty(_storePath))
                {
                    _storePath = Path.Combine(Paths.ConfigPath, BuildMetadata.PluginGuid + ".locks.txt");
                }

                LoadLockedIdsUnlocked();
            }
        }

        private static void LoadLockedIdsUnlocked()
        {
            _loaded = true;
            try
            {
                if (!string.IsNullOrEmpty(_storePath) && File.Exists(_storePath))
                {
                    string text = File.ReadAllText(_storePath);
                    Locks.LoadFromText(text);
                }
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"[ItemLock] Could not read lock sidecar '{_storePath}': {ex.Message}");
            }
        }

        private static void SaveUnlocked()
        {
            if (string.IsNullOrEmpty(_storePath))
            {
                return;
            }

            try
            {
                string dir = Path.GetDirectoryName(_storePath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                File.WriteAllText(_storePath, Locks.Serialize());
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"[ItemLock] Could not save lock sidecar '{_storePath}': {ex.Message}");
            }
        }
    }
}

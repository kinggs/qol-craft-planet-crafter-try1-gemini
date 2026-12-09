using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace QolCraftPlanetCrafter.Logic
{
    /// <summary>
    /// Engine-free set of player-locked backpack WorldObject IDs (Alt+Click).
    /// Persisted in a local mod sidecar file so game saves remain 100% vanilla.
    /// </summary>
    public sealed class ItemLockSet
    {
        public const int MaxPersistedLocks = 1024;
        private readonly HashSet<int> _lockedIds = new HashSet<int>();

        public int Count => _lockedIds.Count;

        public bool IsLocked(int worldObjectId)
        {
            return worldObjectId > 0 && _lockedIds.Contains(worldObjectId);
        }

        public bool Toggle(int worldObjectId)
        {
            if (worldObjectId <= 0)
            {
                return false;
            }

            if (_lockedIds.Remove(worldObjectId))
            {
                return false;
            }

            if (_lockedIds.Count >= MaxPersistedLocks)
            {
                return false;
            }

            _lockedIds.Add(worldObjectId);
            return true;
        }

        public bool SetLocked(int worldObjectId, bool locked)
        {
            if (worldObjectId <= 0)
            {
                return false;
            }

            if (locked)
            {
                if (_lockedIds.Count >= MaxPersistedLocks && !_lockedIds.Contains(worldObjectId))
                {
                    return false;
                }

                return _lockedIds.Add(worldObjectId);
            }

            return _lockedIds.Remove(worldObjectId);
        }

        public int PruneToExisting(IEnumerable<int> existingWorldObjectIds)
        {
            if (existingWorldObjectIds == null || _lockedIds.Count == 0)
            {
                return 0;
            }

            var live = new HashSet<int>(existingWorldObjectIds);
            return _lockedIds.RemoveWhere(id => !live.Contains(id));
        }

        public IReadOnlyList<int> SnapshotSorted()
        {
            if (_lockedIds.Count == 0)
            {
                return Array.Empty<int>();
            }

            return _lockedIds.OrderBy(id => id).ToList();
        }

        public void Clear()
        {
            _lockedIds.Clear();
        }

        public string Serialize()
        {
            var sb = new StringBuilder();
            sb.AppendLine("# QolCraftPlanetCrafter Alt+Click locked backpack WorldObject IDs (local sidecar, zero save edits)");
            foreach (int id in _lockedIds.OrderBy(x => x))
            {
                sb.AppendLine(id.ToString(CultureInfo.InvariantCulture));
            }

            return sb.ToString();
        }

        public void LoadFromText(string content)
        {
            _lockedIds.Clear();
            if (string.IsNullOrWhiteSpace(content))
            {
                return;
            }

            string[] lines = content.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < lines.Length; i++)
            {
                string trimmed = lines[i].Trim();
                if (trimmed.Length == 0 || trimmed[0] == '#')
                {
                    continue;
                }

                if (int.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out int id) && id > 0)
                {
                    _lockedIds.Add(id);
                    if (_lockedIds.Count >= MaxPersistedLocks)
                    {
                        break;
                    }
                }
            }
        }
    }
}

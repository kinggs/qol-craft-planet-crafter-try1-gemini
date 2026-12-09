using System;
using System.Globalization;
using System.Text;

namespace QolCraftPlanetCrafter.Logic
{
    public enum SessionRole
    {
        MainMenu = 0,
        SoloOrHost = 1,
        Guest = 2
    }

    public sealed class SessionStatusSnapshot
    {
        public string LocalDisplayVersion { get; }
        public string GameVersion { get; }
        public SessionRole Role { get; }
        public PeerHandshakeState GuestHandshakeState { get; }
        public string HostDisplayVersion { get; }
        public int ConnectedModdedPeers { get; }
        public QuickDepositPolicy EffectiveHostPolicy { get; }
        public string HotkeyLabel { get; }
        public string PrivateTag { get; }

        public SessionStatusSnapshot(
            string localDisplayVersion,
            string gameVersion,
            SessionRole role,
            PeerHandshakeState guestHandshakeState,
            string hostDisplayVersion,
            int connectedModdedPeers,
            QuickDepositPolicy effectiveHostPolicy,
            string hotkeyLabel,
            string privateTag)
        {
            LocalDisplayVersion = localDisplayVersion ?? string.Empty;
            GameVersion = gameVersion ?? string.Empty;
            Role = role;
            GuestHandshakeState = guestHandshakeState;
            HostDisplayVersion = hostDisplayVersion ?? string.Empty;
            ConnectedModdedPeers = Math.Max(0, connectedModdedPeers);
            EffectiveHostPolicy = effectiveHostPolicy ?? QuickDepositPolicy.Default;
            HotkeyLabel = string.IsNullOrWhiteSpace(hotkeyLabel) ? "G" : hotkeyLabel;
            PrivateTag = string.IsNullOrWhiteSpace(privateTag) ? ContainerFilter.DefaultPrivateTag : privateTag;
        }
    }

    public static class SessionStatusFormatter
    {
        public static string FormatBuildLine(SessionStatusSnapshot snapshot)
        {
            if (snapshot == null)
            {
                return "Build: unknown";
            }

            if (string.IsNullOrWhiteSpace(snapshot.GameVersion))
            {
                return "Build: " + snapshot.LocalDisplayVersion;
            }

            return "Build: " + snapshot.LocalDisplayVersion + " (Game v" + snapshot.GameVersion + ")";
        }

        public static string FormatSyncLine(SessionStatusSnapshot snapshot)
        {
            if (snapshot == null)
            {
                return "Sync: Main Menu";
            }

            switch (snapshot.Role)
            {
                case SessionRole.MainMenu:
                    return "Sync: Main Menu (not in world)";

                case SessionRole.SoloOrHost:
                    if (snapshot.ConnectedModdedPeers > 0)
                    {
                        string peerWord = snapshot.ConnectedModdedPeers == 1 ? "modded guest" : "modded guests";
                        return string.Format(
                            CultureInfo.InvariantCulture,
                            "Sync: Host ({0} {1} synced, max reach {2:0.#}m)",
                            snapshot.ConnectedModdedPeers,
                            peerWord,
                            snapshot.EffectiveHostPolicy.MaxReachMeters);
                    }

                    return string.Format(
                        CultureInfo.InvariantCulture,
                        "Sync: Solo / Host (max reach {0:0.#}m, LOS {1})",
                        snapshot.EffectiveHostPolicy.MaxReachMeters,
                        snapshot.EffectiveHostPolicy.RequireLineOfSight ? "ON" : "OFF");

                case SessionRole.Guest:
                    switch (snapshot.GuestHandshakeState)
                    {
                        case PeerHandshakeState.Synced:
                            return string.Format(
                                CultureInfo.InvariantCulture,
                                "Sync: Connected & Matched (host {0}, max reach {1:0.#}m)",
                                snapshot.HostDisplayVersion,
                                snapshot.EffectiveHostPolicy.MaxReachMeters);

                        case PeerHandshakeState.VersionMismatch:
                            return string.Format(
                                CultureInfo.InvariantCulture,
                                "Sync: VERSION MISMATCH (host {0} vs local {1})",
                                snapshot.HostDisplayVersion,
                                snapshot.LocalDisplayVersion);

                        case PeerHandshakeState.Handshaking:
                            return "Sync: Handshaking with host...";

                        case PeerHandshakeState.VanillaHost:
                            return "Sync: Vanilla host (Quick Deposit requires host mod)";

                        default:
                            return "Sync: Disconnected";
                    }

                default:
                    return "Sync: Unknown";
            }
        }

        public static string FormatHeaderBlock(SessionStatusSnapshot snapshot)
        {
            var sb = new StringBuilder();
            sb.AppendLine(FormatBuildLine(snapshot));
            sb.AppendLine(FormatSyncLine(snapshot));
            if (snapshot != null)
            {
                sb.Append("Hotkey: ");
                sb.Append(snapshot.HotkeyLabel);
                sb.Append("  |  Lock item: Alt+Click  |  Private tag: ");
                sb.Append(snapshot.PrivateTag);
            }

            return sb.ToString();
        }
    }
}

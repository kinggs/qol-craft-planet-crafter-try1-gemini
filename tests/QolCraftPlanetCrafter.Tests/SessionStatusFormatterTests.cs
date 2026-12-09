using NUnit.Framework;
using QolCraftPlanetCrafter.Logic;

namespace QolCraftPlanetCrafter.Tests
{
    [TestFixture]
    public sealed class SessionStatusFormatterTests
    {
        [Test]
        public void FormatsSoloAndHostWithSyncedPeers()
        {
            var solo = new SessionStatusSnapshot(
                "0.1.0+b5.abc1234",
                "2.104",
                SessionRole.SoloOrHost,
                PeerHandshakeState.Disconnected,
                string.Empty,
                0,
                new QuickDepositPolicy(true, 10f, 0, false, 1),
                "G",
                "[private]");

            Assert.That(SessionStatusFormatter.FormatBuildLine(solo), Is.EqualTo("Build: 0.1.0+b5.abc1234 (Game v2.104)"));
            Assert.That(SessionStatusFormatter.FormatSyncLine(solo), Is.EqualTo("Sync: Solo / Host (max reach 10m, LOS OFF)"));

            var hostWithGuests = new SessionStatusSnapshot(
                "0.1.0+b5.abc1234",
                "2.104",
                SessionRole.SoloOrHost,
                PeerHandshakeState.Disconnected,
                string.Empty,
                2,
                new QuickDepositPolicy(true, 12f, 0, false, 1),
                "G",
                "[private]");

            Assert.That(SessionStatusFormatter.FormatSyncLine(hostWithGuests), Is.EqualTo("Sync: Host (2 modded guests synced, max reach 12m)"));
        }

        [Test]
        public void FormatsGuestSyncedMismatchAndVanillaHost()
        {
            var synced = new SessionStatusSnapshot(
                "0.1.0+b5.abc1234",
                "2.104",
                SessionRole.Guest,
                PeerHandshakeState.Synced,
                "0.1.0+b5.abc1234",
                0,
                new QuickDepositPolicy(true, 10f, 0, false, 1),
                "G",
                "[private]");

            Assert.That(SessionStatusFormatter.FormatSyncLine(synced), Is.EqualTo("Sync: Connected & Matched (host 0.1.0+b5.abc1234, max reach 10m)"));

            var mismatch = new SessionStatusSnapshot(
                "0.1.0+b5.abc1234",
                "2.104",
                SessionRole.Guest,
                PeerHandshakeState.VersionMismatch,
                "0.1.0+b3.old0000",
                0,
                QuickDepositPolicy.Default,
                "G",
                "[private]");

            Assert.That(SessionStatusFormatter.FormatSyncLine(mismatch), Is.EqualTo("Sync: VERSION MISMATCH (host 0.1.0+b3.old0000 vs local 0.1.0+b5.abc1234)"));

            var vanilla = new SessionStatusSnapshot(
                "0.1.0+b5.abc1234",
                "2.104",
                SessionRole.Guest,
                PeerHandshakeState.VanillaHost,
                string.Empty,
                0,
                QuickDepositPolicy.Default,
                "G",
                "[private]");

            Assert.That(SessionStatusFormatter.FormatSyncLine(vanilla), Is.EqualTo("Sync: Vanilla host (Quick Deposit requires host mod)"));
        }
    }
}

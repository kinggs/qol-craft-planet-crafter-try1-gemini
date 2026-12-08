using NUnit.Framework;
using QolCraftPlanetCrafter.Logic;

namespace QolCraftPlanetCrafter.Tests
{
    [TestFixture]
    public sealed class ProtocolCodecTests
    {
        [Test]
        public void Hello_RoundTripsCleanly()
        {
            byte[] encoded = ProtocolCodec.EncodeHello(new HelloMessage(1, "0.1.0+b4.abc1234"));
            bool ok = ProtocolCodec.TryDecodeHello(encoded, out HelloMessage decoded);

            Assert.That(ok, Is.True);
            Assert.That(decoded.ProtocolVersion, Is.EqualTo(1));
            Assert.That(decoded.DisplayVersion, Is.EqualTo("0.1.0+b4.abc1234"));
        }

        [Test]
        public void HelloAck_RoundTripsPolicyAndVersion()
        {
            var policy = new QuickDepositPolicy(true, 12.5f, 20, true, 2);
            byte[] encoded = ProtocolCodec.EncodeHelloAck(new HelloAckMessage(1, "0.1.0+b4.abc1234", policy));
            bool ok = ProtocolCodec.TryDecodeHelloAck(encoded, out HelloAckMessage decoded);

            Assert.That(ok, Is.True);
            Assert.That(decoded.ProtocolVersion, Is.EqualTo(1));
            Assert.That(decoded.DisplayVersion, Is.EqualTo("0.1.0+b4.abc1234"));
            Assert.That(decoded.HostPolicy.Enabled, Is.True);
            Assert.That(decoded.HostPolicy.MaxReachMeters, Is.EqualTo(12.5f));
            Assert.That(decoded.HostPolicy.MaxItemsPerTransfer, Is.EqualTo(20));
            Assert.That(decoded.HostPolicy.RequireLineOfSight, Is.True);
            Assert.That(decoded.HostPolicy.DefaultKeepPerConsumableKind, Is.EqualTo(2));
        }

        [Test]
        public void RequestAndResponse_RoundTripAndPreserveBlockCounts()
        {
            byte[] reqBytes = ProtocolCodec.EncodeRequest(new QuickDepositRequestMessage(42, 7.5f, 1));
            Assert.That(ProtocolCodec.TryDecodeRequest(reqBytes, out QuickDepositRequestMessage req), Is.True);
            Assert.That(req.OperationId, Is.EqualTo(42u));
            Assert.That(req.RequestedReachMeters, Is.EqualTo(7.5f));
            Assert.That(req.KeepPerConsumableKind, Is.EqualTo(1));

            var resp = new QuickDepositResponseMessage(
                42,
                QuickDepositResponseStatus.Ok,
                7,
                2,
                new[] { new ItemBlockCount(1001, "Iron", 3) },
                new[] { new ItemBlockCount(1002, "Titanium", 1) },
                2,
                1);

            byte[] respBytes = ProtocolCodec.EncodeResponse(resp);
            Assert.That(ProtocolCodec.TryDecodeResponse(respBytes, out QuickDepositResponseMessage decoded), Is.True);
            Assert.That(decoded.OperationId, Is.EqualTo(42u));
            Assert.That(decoded.Status, Is.EqualTo(QuickDepositResponseStatus.Ok));
            Assert.That(decoded.DepositedCount, Is.EqualTo(7));
            Assert.That(decoded.DestinationCount, Is.EqualTo(2));
            Assert.That(decoded.BlockedByFull.Count, Is.EqualTo(1));
            Assert.That(decoded.BlockedByFull[0].DisplayName, Is.EqualTo("Iron"));
            Assert.That(decoded.BlockedByFull[0].Count, Is.EqualTo(3));
            Assert.That(decoded.BlockedByBusy.Count, Is.EqualTo(1));
            Assert.That(decoded.BlockedByBusy[0].DisplayName, Is.EqualTo("Titanium"));
            Assert.That(decoded.UnmatchedCount, Is.EqualTo(2));
            Assert.That(decoded.ProtectedCount, Is.EqualTo(1));
        }

        [Test]
        public void Decoder_HandlesTruncatedAndMalformedPayloadsSafely()
        {
            Assert.That(ProtocolCodec.TryDecodeHello(new byte[] { 1 }, out _), Is.False);
            Assert.That(ProtocolCodec.TryDecodeRequest(new byte[] { 1, 2, 3 }, out _), Is.False);
            Assert.That(ProtocolCodec.TryDecodeResponse(new byte[] { 1, 2 }, out _), Is.False);

            // Backward-safe minimal Hello (protocol version only, no trailing DisplayVersion)
            Assert.That(ProtocolCodec.TryDecodeHello(new byte[] { 1, 0 }, out HelloMessage minimal), Is.True);
            Assert.That(minimal.ProtocolVersion, Is.EqualTo(1));
            Assert.That(minimal.DisplayVersion, Is.EqualTo(string.Empty));
        }
    }
}

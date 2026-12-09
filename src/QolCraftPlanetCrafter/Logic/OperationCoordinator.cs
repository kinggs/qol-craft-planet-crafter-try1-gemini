using System;
using System.Collections.Generic;

namespace QolCraftPlanetCrafter.Logic
{
    public enum PeerHandshakeState
    {
        Disconnected = 0,
        Handshaking = 1,
        VanillaHost = 2,
        Synced = 3,
        VersionMismatch = 4
    }

    public sealed class ClientOperationState
    {
        public const double DefaultTimeoutSeconds = 5.0;
        public const double HelloRetrySeconds = 2.5;
        public const double HelloGiveUpSeconds = 6.0;

        private uint _nextOpId = 1;
        private uint? _inFlightOpId;
        private double _inFlightSentAt;
        private double _helloStartedAt;
        private bool _helloRetried;

        public PeerHandshakeState HandshakeState { get; private set; } = PeerHandshakeState.Disconnected;
        public string HostDisplayVersion { get; private set; } = string.Empty;
        public QuickDepositPolicy HostPolicy { get; private set; } = QuickDepositPolicy.Default;
        public bool HasInFlightOperation => _inFlightOpId.HasValue;
        public uint? InFlightOperationId => _inFlightOpId;

        public void BeginHandshake(double nowSeconds)
        {
            ResetSession();
            HandshakeState = PeerHandshakeState.Handshaking;
            _helloStartedAt = nowSeconds;
            _helloRetried = false;
        }

        public bool ShouldRetryHello(double nowSeconds)
        {
            if (HandshakeState != PeerHandshakeState.Handshaking || _helloRetried)
            {
                return false;
            }

            if (nowSeconds - _helloStartedAt >= HelloRetrySeconds)
            {
                _helloRetried = true;
                return true;
            }

            return false;
        }

        public bool PollHandshakeTimeout(double nowSeconds)
        {
            if (HandshakeState == PeerHandshakeState.Handshaking && nowSeconds - _helloStartedAt >= HelloGiveUpSeconds)
            {
                HandshakeState = PeerHandshakeState.VanillaHost;
                return true;
            }

            return false;
        }

        public void ApplyHelloAck(HelloAckMessage ack, string localDisplayVersion)
        {
            if (ack == null)
            {
                return;
            }

            HostDisplayVersion = ack.DisplayVersion ?? string.Empty;
            HostPolicy = ack.HostPolicy ?? QuickDepositPolicy.Default;

            bool versionMatches = string.Equals(
                HostDisplayVersion,
                localDisplayVersion ?? string.Empty,
                StringComparison.Ordinal);

            HandshakeState = versionMatches ? PeerHandshakeState.Synced : PeerHandshakeState.VersionMismatch;
        }

        public bool TryBeginOperation(double nowSeconds, out uint operationId)
        {
            if (_inFlightOpId.HasValue && nowSeconds - _inFlightSentAt < DefaultTimeoutSeconds)
            {
                operationId = 0;
                return false;
            }

            operationId = _nextOpId++;
            if (_nextOpId == 0)
            {
                _nextOpId = 1;
            }

            _inFlightOpId = operationId;
            _inFlightSentAt = nowSeconds;
            return true;
        }

        public bool TryCompleteOperation(uint operationId)
        {
            if (!_inFlightOpId.HasValue || _inFlightOpId.Value != operationId)
            {
                return false;
            }

            _inFlightOpId = null;
            return true;
        }

        public bool PollOperationTimeout(double nowSeconds)
        {
            if (_inFlightOpId.HasValue && nowSeconds - _inFlightSentAt >= DefaultTimeoutSeconds)
            {
                _inFlightOpId = null;
                return true;
            }

            return false;
        }

        public void ResetSession()
        {
            HandshakeState = PeerHandshakeState.Disconnected;
            HostDisplayVersion = string.Empty;
            HostPolicy = QuickDepositPolicy.Default;
            _inFlightOpId = null;
            _inFlightSentAt = 0;
            _helloStartedAt = 0;
            _helloRetried = false;
        }
    }

    public sealed class HostPeerRegistry
    {
        private readonly Dictionary<ulong, string> _knownPeers = new Dictionary<ulong, string>();
        private readonly Dictionary<ulong, Dictionary<uint, QuickDepositResponseMessage>> _completedOps =
            new Dictionary<ulong, Dictionary<uint, QuickDepositResponseMessage>>();

        private const int MaxCachedOpsPerPeer = 16;

        public int KnownPeerCount => _knownPeers.Count;

        public void RegisterPeer(ulong clientId, string displayVersion)
        {
            _knownPeers[clientId] = displayVersion ?? string.Empty;
        }

        public bool IsKnownPeer(ulong clientId)
        {
            return _knownPeers.ContainsKey(clientId);
        }

        public bool TryGetPeerVersion(ulong clientId, out string displayVersion)
        {
            return _knownPeers.TryGetValue(clientId, out displayVersion);
        }

        public bool TryGetRecordedResponse(ulong clientId, uint operationId, out QuickDepositResponseMessage response)
        {
            response = null;
            if (_completedOps.TryGetValue(clientId, out Dictionary<uint, QuickDepositResponseMessage> ops))
            {
                return ops.TryGetValue(operationId, out response);
            }

            return false;
        }

        public void RecordResponse(ulong clientId, QuickDepositResponseMessage response)
        {
            if (response == null)
            {
                return;
            }

            if (!_completedOps.TryGetValue(clientId, out Dictionary<uint, QuickDepositResponseMessage> ops))
            {
                ops = new Dictionary<uint, QuickDepositResponseMessage>();
                _completedOps[clientId] = ops;
            }

            if (ops.Count >= MaxCachedOpsPerPeer)
            {
                uint oldestKey = uint.MaxValue;
                foreach (uint key in ops.Keys)
                {
                    if (key < oldestKey)
                    {
                        oldestKey = key;
                    }
                }

                if (oldestKey != uint.MaxValue)
                {
                    ops.Remove(oldestKey);
                }
            }

            ops[response.OperationId] = response;
        }

        public void OnPeerDisconnected(ulong clientId)
        {
            _knownPeers.Remove(clientId);
            // Keep _completedOps across disconnect/reconnect so a retried operationId
            // returns its authoritative outcome rather than re-executing.
        }

        public void ClearAll()
        {
            _knownPeers.Clear();
            _completedOps.Clear();
        }
    }
}

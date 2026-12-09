using System;
using HarmonyLib;
using QolCraftPlanetCrafter.Logic;
using SpaceCraft;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace QolCraftPlanetCrafter
{
    internal static class CoopSession
    {
        private const string MsgHello = "QolCraft.PlanetCrafter.Hello";
        private const string MsgHelloAck = "QolCraft.PlanetCrafter.HelloAck";
        private const string MsgQuickDepositReq = "QolCraft.PlanetCrafter.QuickDepositReq";
        private const string MsgQuickDepositRes = "QolCraft.PlanetCrafter.QuickDepositRes";

        private static readonly HostPeerRegistry HostRegistry = new HostPeerRegistry();
        private static readonly ClientOperationState ClientState = new ClientOperationState();

        private static bool _handlersRegistered;
        private static bool _shownSyncNotice;
        private static bool _shownVanillaHostNotice;

        public static ClientOperationState Client => ClientState;

        public static SessionStatusSnapshot GetStatusSnapshot()
        {
            ModConfig settings = Plugin.Settings;
            string hotkey = settings != null ? settings.ResolveHotkey().ToString() : "G";
            string privateTag = settings != null ? settings.PrivateLockerTag.Value : ContainerFilter.DefaultPrivateTag;
            QuickDepositPolicy localHostPolicy = settings != null ? settings.BuildHostPolicy() : QuickDepositPolicy.Default;

            NetworkManager nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsListening)
            {
                return new SessionStatusSnapshot(
                    BuildMetadata.DisplayVersion,
                    Application.version,
                    SessionRole.MainMenu,
                    PeerHandshakeState.Disconnected,
                    string.Empty,
                    0,
                    localHostPolicy,
                    hotkey,
                    privateTag);
            }

            if (nm.IsServer)
            {
                return new SessionStatusSnapshot(
                    BuildMetadata.DisplayVersion,
                    Application.version,
                    SessionRole.SoloOrHost,
                    PeerHandshakeState.Disconnected,
                    string.Empty,
                    HostRegistry.KnownPeerCount,
                    localHostPolicy,
                    hotkey,
                    privateTag);
            }

            return new SessionStatusSnapshot(
                BuildMetadata.DisplayVersion,
                Application.version,
                SessionRole.Guest,
                ClientState.HandshakeState,
                ClientState.HostDisplayVersion,
                0,
                ClientState.HostPolicy,
                hotkey,
                privateTag);
        }

        public static void RegisterIfNeeded()
        {
            NetworkManager nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsListening || nm.CustomMessagingManager == null)
            {
                return;
            }

            if (_handlersRegistered)
            {
                return;
            }

            CustomMessagingManager cmm = nm.CustomMessagingManager;
            if (nm.IsServer)
            {
                cmm.RegisterNamedMessageHandler(MsgHello, OnHostReceivedHello);
                cmm.RegisterNamedMessageHandler(MsgQuickDepositReq, OnHostReceivedQuickDepositReq);
                nm.OnClientDisconnectCallback += OnHostClientDisconnected;
                HostRegistry.ClearAll();
            }
            else
            {
                cmm.RegisterNamedMessageHandler(MsgHelloAck, OnClientReceivedHelloAck);
                cmm.RegisterNamedMessageHandler(MsgQuickDepositRes, OnClientReceivedQuickDepositRes);
                _shownSyncNotice = false;
                _shownVanillaHostNotice = false;
                ClientState.BeginHandshake(Time.unscaledTime);
                SendClientHello();
            }

            _handlersRegistered = true;
            Plugin.Log.LogInfo($"Co-op session initialized (IsServer={nm.IsServer}, IsClient={nm.IsClient}, DisplayVersion={BuildMetadata.DisplayVersion}).");
        }

        public static void UnregisterAndReset()
        {
            NetworkManager nm = NetworkManager.Singleton;
            if (_handlersRegistered && nm != null)
            {
                if (nm.CustomMessagingManager != null)
                {
                    nm.CustomMessagingManager.UnregisterNamedMessageHandler(MsgHello);
                    nm.CustomMessagingManager.UnregisterNamedMessageHandler(MsgHelloAck);
                    nm.CustomMessagingManager.UnregisterNamedMessageHandler(MsgQuickDepositReq);
                    nm.CustomMessagingManager.UnregisterNamedMessageHandler(MsgQuickDepositRes);
                }

                nm.OnClientDisconnectCallback -= OnHostClientDisconnected;
            }

            _handlersRegistered = false;
            _shownSyncNotice = false;
            _shownVanillaHostNotice = false;
            HostRegistry.ClearAll();
            ClientState.ResetSession();
            WorldContainerScanner.ClearCaches();
        }

        public static void Tick()
        {
            NetworkManager nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsListening)
            {
                if (_handlersRegistered)
                {
                    UnregisterAndReset();
                }

                return;
            }

            if (!_handlersRegistered)
            {
                RegisterIfNeeded();
                return;
            }

            if (nm.IsServer)
            {
                return;
            }

            double now = Time.unscaledTime;
            if (ClientState.ShouldRetryHello(now))
            {
                Plugin.Log.LogInfo($"[Coop] Retrying Hello handshake with host (version={BuildMetadata.DisplayVersion}).");
                SendClientHello();
            }

            if (ClientState.PollHandshakeTimeout(now))
            {
                Plugin.Log.LogInfo("[Coop] No QoL Craft HelloAck received from host; assuming vanilla host.");
            }

            if (ClientState.PollOperationTimeout(now))
            {
                Plugin.Log.LogWarning("[QuickDeposit] Guest request timed out waiting for host response.");
                QuickDepositController.ShowToast("Quick Deposit timed out waiting for host");
            }
        }

        public static void RequestQuickDepositAsClient(QuickDepositRequestOptions options)
        {
            NetworkManager nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsListening || nm.IsServer)
            {
                return;
            }

            if (ClientState.HandshakeState == PeerHandshakeState.VanillaHost
                || ClientState.HandshakeState == PeerHandshakeState.Disconnected)
            {
                if (!_shownVanillaHostNotice)
                {
                    _shownVanillaHostNotice = true;
                }

                QuickDepositController.ShowToast("Quick Deposit requires the host to have QoL Craft");
                return;
            }

            if (ClientState.HandshakeState == PeerHandshakeState.Handshaking)
            {
                QuickDepositController.ShowToast("Waiting for host QoL Craft handshake...");
                return;
            }

            if (!ClientState.HostPolicy.Enabled)
            {
                QuickDepositController.ShowToast("Quick Deposit is disabled by the host");
                return;
            }

            double now = Time.unscaledTime;
            if (!ClientState.TryBeginOperation(now, out uint opId))
            {
                return;
            }

            float reach = DepositPlanner.ResolveEffectiveReach(ClientState.HostPolicy, options.RequestedReachMeters);
            byte[] payload = ProtocolCodec.EncodeRequest(
                new QuickDepositRequestMessage(
                    opId,
                    reach,
                    options.KeepPerConsumableKind,
                    options.RestockEnabled,
                    options.PullFromProducers,
                    options.ConsumableTargets,
                    options.LockedWorldObjectIds));

            SendNamedPayload(MsgQuickDepositReq, NetworkManager.ServerClientId, payload);
        }

        private static void SendClientHello()
        {
            byte[] payload = ProtocolCodec.EncodeHello(
                new HelloMessage(ProtocolCodec.CurrentProtocolVersion, BuildMetadata.DisplayVersion));
            SendNamedPayload(MsgHello, NetworkManager.ServerClientId, payload);
        }

        private static void OnHostClientDisconnected(ulong clientId)
        {
            HostRegistry.OnPeerDisconnected(clientId);
        }

        private static void OnHostReceivedHello(ulong senderClientId, FastBufferReader reader)
        {
            byte[] bytes = ReadAllBytes(reader);
            if (!ProtocolCodec.TryDecodeHello(bytes, out HelloMessage hello))
            {
                Plugin.Log.LogWarning($"Ignored malformed Hello from client {senderClientId}.");
                return;
            }

            HostRegistry.RegisterPeer(senderClientId, hello.DisplayVersion);
            Plugin.Log.LogInfo(
                $"QoL Craft peer connected: client={senderClientId}, protocol={hello.ProtocolVersion}, version={hello.DisplayVersion}.");

            if (!string.Equals(hello.DisplayVersion, BuildMetadata.DisplayVersion, StringComparison.Ordinal))
            {
                Plugin.Log.LogWarning(
                    $"Version mismatch with client {senderClientId}: host={BuildMetadata.DisplayVersion}, guest={hello.DisplayVersion}.");
            }

            QuickDepositPolicy policy = Plugin.Settings != null
                ? Plugin.Settings.BuildHostPolicy()
                : QuickDepositPolicy.Default;

            byte[] ackBytes = ProtocolCodec.EncodeHelloAck(
                new HelloAckMessage(ProtocolCodec.CurrentProtocolVersion, BuildMetadata.DisplayVersion, policy));

            SendNamedPayload(MsgHelloAck, senderClientId, ackBytes);
        }

        private static void OnHostReceivedQuickDepositReq(ulong senderClientId, FastBufferReader reader)
        {
            if (!HostRegistry.IsKnownPeer(senderClientId))
            {
                // Host never sends custom traffic to peers that have not opted in via Hello.
                return;
            }

            byte[] bytes = ReadAllBytes(reader);
            if (!ProtocolCodec.TryDecodeRequest(bytes, out QuickDepositRequestMessage request))
            {
                Plugin.Log.LogWarning($"Ignored malformed QuickDepositReq from client {senderClientId}.");
                return;
            }

            if (HostRegistry.TryGetRecordedResponse(senderClientId, request.OperationId, out QuickDepositResponseMessage cached))
            {
                SendNamedPayload(MsgQuickDepositRes, senderClientId, ProtocolCodec.EncodeResponse(cached));
                return;
            }

            QuickDepositPolicy policy = Plugin.Settings != null
                ? Plugin.Settings.BuildHostPolicy()
                : QuickDepositPolicy.Default;

            string privateTag = Plugin.Settings != null
                ? Plugin.Settings.PrivateLockerTag.Value
                : ContainerFilter.DefaultPrivateTag;

            QuickDepositResponseMessage response = QuickDepositExecutor.ExecuteOnServer(
                senderClientId,
                request.OperationId,
                policy,
                request.ToRequestOptions(),
                privateTag);

            HostRegistry.RecordResponse(senderClientId, response);
            SendNamedPayload(MsgQuickDepositRes, senderClientId, ProtocolCodec.EncodeResponse(response));
        }

        private static void OnClientReceivedHelloAck(ulong senderClientId, FastBufferReader reader)
        {
            byte[] bytes = ReadAllBytes(reader);
            if (!ProtocolCodec.TryDecodeHelloAck(bytes, out HelloAckMessage ack))
            {
                Plugin.Log.LogWarning("Ignored malformed HelloAck from host.");
                return;
            }

            ClientState.ApplyHelloAck(ack, BuildMetadata.DisplayVersion);
            Plugin.Log.LogInfo(
                $"QoL Craft host handshake complete: host={ack.DisplayVersion}, local={BuildMetadata.DisplayVersion}, state={ClientState.HandshakeState}, maxReach={ack.HostPolicy.MaxReachMeters:0.0}m.");

            if (!_shownSyncNotice)
            {
                _shownSyncNotice = true;
                if (ClientState.HandshakeState == PeerHandshakeState.VersionMismatch)
                {
                    QuickDepositController.ShowToast(
                        $"QoL Craft version mismatch (host {ack.DisplayVersion} vs local {BuildMetadata.DisplayVersion})");
                }
                else
                {
                    QuickDepositController.ShowToast("QoL Craft co-op sync active");
                }
            }
        }

        private static void OnClientReceivedQuickDepositRes(ulong senderClientId, FastBufferReader reader)
        {
            byte[] bytes = ReadAllBytes(reader);
            if (!ProtocolCodec.TryDecodeResponse(bytes, out QuickDepositResponseMessage response))
            {
                Plugin.Log.LogWarning("Ignored malformed QuickDepositRes from host.");
                return;
            }

            if (!ClientState.TryCompleteOperation(response.OperationId))
            {
                return;
            }

            if (response.Status == QuickDepositResponseStatus.DisabledByHost)
            {
                QuickDepositController.ShowToast("Quick Deposit is disabled by the host");
                return;
            }

            if (response.Status != QuickDepositResponseStatus.Ok)
            {
                QuickDepositController.ShowToast("Quick Deposit unavailable right now");
                return;
            }

            string summary = DepositFeedbackFormatter.FormatOutcome(
                response.DepositedCount,
                response.DestinationCount,
                response.BlockedByFull,
                response.BlockedByBusy,
                response.UnmatchedCount,
                response.ProtectedCount,
                response.RestockedCount,
                response.RestockedItems,
                response.Shortfalls,
                response.BackpackFullForRestockCount);

            Plugin.Log.LogInfo($"[QuickDeposit] Guest op={response.OperationId}: {summary}");
            QuickDepositController.ShowToast(summary);
        }

        private static void SendNamedPayload(string messageName, ulong targetClientId, byte[] payload)
        {
            NetworkManager nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsListening || nm.CustomMessagingManager == null || payload == null)
            {
                return;
            }

            int capacity = sizeof(int) + payload.Length;
            using (var writer = new FastBufferWriter(capacity, Allocator.Temp))
            {
                writer.WriteValueSafe(payload.Length);
                if (payload.Length > 0)
                {
                    writer.WriteBytesSafe(payload, payload.Length);
                }

                nm.CustomMessagingManager.SendNamedMessage(
                    messageName,
                    targetClientId,
                    writer,
                    NetworkDelivery.ReliableSequenced);
            }
        }

        private static byte[] ReadAllBytes(FastBufferReader reader)
        {
            if (!reader.TryBeginRead(sizeof(int)))
            {
                return Array.Empty<byte>();
            }

            reader.ReadValue(out int length);
            if (length <= 0 || length > 65536 || !reader.TryBeginRead(length))
            {
                return Array.Empty<byte>();
            }

            byte[] buffer = new byte[length];
            reader.ReadBytes(ref buffer, length);
            return buffer;
        }
    }

    [HarmonyPatch(typeof(InventoriesHandler))]
    internal static class InventoriesHandlerLifecyclePatch
    {
        [HarmonyPostfix]
        [HarmonyPatch(nameof(InventoriesHandler.OnNetworkSpawn))]
        private static void PostfixOnNetworkSpawn()
        {
            CoopSession.RegisterIfNeeded();
        }

        [HarmonyPostfix]
        [HarmonyPatch(nameof(InventoriesHandler.OnDestroy))]
        private static void PostfixOnDestroy()
        {
            CoopSession.UnregisterAndReset();
        }
    }
}

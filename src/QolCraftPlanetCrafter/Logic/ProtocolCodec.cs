using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace QolCraftPlanetCrafter.Logic
{
    public enum QuickDepositResponseStatus : byte
    {
        Ok = 0,
        DisabledByHost = 1,
        Rejected = 2,
        UnsupportedProtocol = 3
    }

    public sealed class HelloMessage
    {
        public ushort ProtocolVersion { get; }
        public string DisplayVersion { get; }

        public HelloMessage(ushort protocolVersion, string displayVersion)
        {
            ProtocolVersion = protocolVersion;
            DisplayVersion = displayVersion ?? string.Empty;
        }
    }

    public sealed class HelloAckMessage
    {
        public ushort ProtocolVersion { get; }
        public string DisplayVersion { get; }
        public QuickDepositPolicy HostPolicy { get; }

        public HelloAckMessage(ushort protocolVersion, string displayVersion, QuickDepositPolicy hostPolicy)
        {
            ProtocolVersion = protocolVersion;
            DisplayVersion = displayVersion ?? string.Empty;
            HostPolicy = hostPolicy ?? QuickDepositPolicy.Default;
        }
    }

    public sealed class QuickDepositRequestMessage
    {
        public uint OperationId { get; }
        public float RequestedReachMeters { get; }
        public int KeepPerConsumableKind { get; }
        public bool RestockEnabled { get; }
        public bool PullFromProducers { get; }
        public ConsumableTargetStock ConsumableTargets { get; }
        public IReadOnlyList<int> LockedWorldObjectIds { get; }

        public QuickDepositRequestMessage(
            uint operationId,
            float requestedReachMeters,
            int keepPerConsumableKind,
            bool restockEnabled = false,
            bool pullFromProducers = true,
            ConsumableTargetStock consumableTargets = null,
            IReadOnlyList<int> lockedWorldObjectIds = null)
        {
            OperationId = operationId;
            RequestedReachMeters = requestedReachMeters;
            KeepPerConsumableKind = QuickDepositPolicy.ClampKeepCount(keepPerConsumableKind);
            RestockEnabled = restockEnabled;
            PullFromProducers = pullFromProducers;
            ConsumableTargets = consumableTargets ?? ConsumableTargetStock.Uniform(KeepPerConsumableKind);
            LockedWorldObjectIds = lockedWorldObjectIds ?? Array.Empty<int>();
        }

        public QuickDepositRequestOptions ToRequestOptions()
        {
            return new QuickDepositRequestOptions(
                RequestedReachMeters,
                KeepPerConsumableKind,
                RestockEnabled,
                PullFromProducers,
                ConsumableTargets,
                LockedWorldObjectIds);
        }
    }

    public sealed class QuickDepositResponseMessage
    {
        public uint OperationId { get; }
        public QuickDepositResponseStatus Status { get; }
        public int DepositedCount { get; }
        public int DestinationCount { get; }
        public IReadOnlyList<ItemBlockCount> BlockedByFull { get; }
        public IReadOnlyList<ItemBlockCount> BlockedByBusy { get; }
        public int UnmatchedCount { get; }
        public int ProtectedCount { get; }
        public int RestockedCount { get; }
        public int RestockSourceCount { get; }
        public int BackpackFullForRestockCount { get; }
        public IReadOnlyList<ItemBlockCount> RestockedItems { get; }
        public IReadOnlyList<ItemBlockCount> Shortfalls { get; }

        public QuickDepositResponseMessage(
            uint operationId,
            QuickDepositResponseStatus status,
            int depositedCount,
            int destinationCount,
            IReadOnlyList<ItemBlockCount> blockedByFull,
            IReadOnlyList<ItemBlockCount> blockedByBusy,
            int unmatchedCount,
            int protectedCount,
            int restockedCount = 0,
            int restockSourceCount = 0,
            int backpackFullForRestockCount = 0,
            IReadOnlyList<ItemBlockCount> restockedItems = null,
            IReadOnlyList<ItemBlockCount> shortfalls = null)
        {
            OperationId = operationId;
            Status = status;
            DepositedCount = Math.Max(0, depositedCount);
            DestinationCount = Math.Max(0, destinationCount);
            BlockedByFull = blockedByFull ?? Array.Empty<ItemBlockCount>();
            BlockedByBusy = blockedByBusy ?? Array.Empty<ItemBlockCount>();
            UnmatchedCount = Math.Max(0, unmatchedCount);
            ProtectedCount = Math.Max(0, protectedCount);
            RestockedCount = Math.Max(0, restockedCount);
            RestockSourceCount = Math.Max(0, restockSourceCount);
            BackpackFullForRestockCount = Math.Max(0, backpackFullForRestockCount);
            RestockedItems = restockedItems ?? Array.Empty<ItemBlockCount>();
            Shortfalls = shortfalls ?? Array.Empty<ItemBlockCount>();
        }

        public static QuickDepositResponseMessage FromPlan(uint operationId, DepositPlanResult plan)
        {
            return new QuickDepositResponseMessage(
                operationId,
                QuickDepositResponseStatus.Ok,
                plan.DepositedCount,
                plan.DestinationCount,
                plan.BlockedByFull,
                plan.BlockedByBusy,
                plan.UnmatchedCount,
                plan.ProtectedCount,
                plan.RestockedCount,
                plan.RestockSourceCount,
                plan.BackpackFullForRestockCount,
                plan.RestockedItems,
                plan.Shortfalls);
        }
    }

    public static class ProtocolCodec
    {
        public const ushort CurrentProtocolVersion = 2;
        public const int MaxBlockEntries = 64;
        public const int MaxLockedIdEntries = 256;

        public static byte[] EncodeHello(HelloMessage message)
        {
            if (message == null)
            {
                throw new ArgumentNullException(nameof(message));
            }

            using (var ms = new MemoryStream())
            using (var writer = new BinaryWriter(ms, Encoding.UTF8, leaveOpen: true))
            {
                writer.Write(message.ProtocolVersion);
                writer.Write(message.DisplayVersion ?? string.Empty);
                writer.Flush();
                return ms.ToArray();
            }
        }

        public static bool TryDecodeHello(byte[] payload, out HelloMessage message)
        {
            message = null;
            if (payload == null || payload.Length < 2)
            {
                return false;
            }

            try
            {
                using (var ms = new MemoryStream(payload))
                using (var reader = new BinaryReader(ms, Encoding.UTF8, leaveOpen: true))
                {
                    ushort protocolVersion = reader.ReadUInt16();
                    string displayVersion = HasRemainingBytes(reader) ? reader.ReadString() : string.Empty;
                    message = new HelloMessage(protocolVersion, displayVersion);
                    return true;
                }
            }
            catch (Exception)
            {
                return false;
            }
        }

        public static byte[] EncodeHelloAck(HelloAckMessage message)
        {
            if (message == null)
            {
                throw new ArgumentNullException(nameof(message));
            }

            QuickDepositPolicy policy = message.HostPolicy ?? QuickDepositPolicy.Default;
            using (var ms = new MemoryStream())
            using (var writer = new BinaryWriter(ms, Encoding.UTF8, leaveOpen: true))
            {
                writer.Write(message.ProtocolVersion);
                writer.Write(message.DisplayVersion ?? string.Empty);
                writer.Write(policy.Enabled);
                writer.Write(policy.MaxReachMeters);
                writer.Write(policy.MaxItemsPerTransfer);
                writer.Write(policy.RequireLineOfSight);
                writer.Write(policy.DefaultKeepPerConsumableKind);
                writer.Write(policy.AllowRestock);
                writer.Write(policy.AllowProducerRestock);
                writer.Flush();
                return ms.ToArray();
            }
        }

        public static bool TryDecodeHelloAck(byte[] payload, out HelloAckMessage message)
        {
            message = null;
            if (payload == null || payload.Length < 2)
            {
                return false;
            }

            try
            {
                using (var ms = new MemoryStream(payload))
                using (var reader = new BinaryReader(ms, Encoding.UTF8, leaveOpen: true))
                {
                    ushort protocolVersion = reader.ReadUInt16();
                    string displayVersion = HasRemainingBytes(reader) ? reader.ReadString() : string.Empty;
                    bool enabled = HasRemainingBytes(reader) ? reader.ReadBoolean() : true;
                    float maxReach = HasRemainingBytes(reader, 4) ? reader.ReadSingle() : QuickDepositPolicy.Default.MaxReachMeters;
                    int maxItems = HasRemainingBytes(reader, 4) ? reader.ReadInt32() : QuickDepositPolicy.Default.MaxItemsPerTransfer;
                    bool requireLos = HasRemainingBytes(reader) ? reader.ReadBoolean() : QuickDepositPolicy.Default.RequireLineOfSight;
                    int defaultKeep = HasRemainingBytes(reader, 4) ? reader.ReadInt32() : QuickDepositPolicy.Default.DefaultKeepPerConsumableKind;
                    bool allowRestock = HasRemainingBytes(reader) ? reader.ReadBoolean() : QuickDepositPolicy.Default.AllowRestock;
                    bool allowProducerRestock = HasRemainingBytes(reader) ? reader.ReadBoolean() : QuickDepositPolicy.Default.AllowProducerRestock;

                    message = new HelloAckMessage(
                        protocolVersion,
                        displayVersion,
                        new QuickDepositPolicy(enabled, maxReach, maxItems, requireLos, defaultKeep, allowRestock, allowProducerRestock));
                    return true;
                }
            }
            catch (Exception)
            {
                return false;
            }
        }

        public static byte[] EncodeRequest(QuickDepositRequestMessage message)
        {
            if (message == null)
            {
                throw new ArgumentNullException(nameof(message));
            }

            ConsumableTargetStock targets = message.ConsumableTargets ?? ConsumableTargetStock.Uniform(message.KeepPerConsumableKind);
            using (var ms = new MemoryStream())
            using (var writer = new BinaryWriter(ms, Encoding.UTF8, leaveOpen: true))
            {
                writer.Write(message.OperationId);
                writer.Write(message.RequestedReachMeters);
                writer.Write(message.KeepPerConsumableKind);
                writer.Write(message.RestockEnabled);
                writer.Write(message.PullFromProducers);
                writer.Write(targets.Water);
                writer.Write(targets.Oxygen);
                writer.Write(targets.Food);
                writer.Write(targets.Purify);
                WriteIntList(writer, message.LockedWorldObjectIds, MaxLockedIdEntries);
                writer.Flush();
                return ms.ToArray();
            }
        }

        public static bool TryDecodeRequest(byte[] payload, out QuickDepositRequestMessage message)
        {
            message = null;
            if (payload == null || payload.Length < 8)
            {
                return false;
            }

            try
            {
                using (var ms = new MemoryStream(payload))
                using (var reader = new BinaryReader(ms, Encoding.UTF8, leaveOpen: true))
                {
                    uint opId = reader.ReadUInt32();
                    float requestedReach = reader.ReadSingle();
                    int keepPerConsumable = HasRemainingBytes(reader, 4) ? reader.ReadInt32() : 1;
                    bool restockEnabled = HasRemainingBytes(reader) && reader.ReadBoolean();
                    bool pullFromProducers = !HasRemainingBytes(reader) || reader.ReadBoolean();

                    ConsumableTargetStock targets;
                    if (HasRemainingBytes(reader, 16))
                    {
                        int water = reader.ReadInt32();
                        int oxygen = reader.ReadInt32();
                        int food = reader.ReadInt32();
                        int purify = reader.ReadInt32();
                        targets = new ConsumableTargetStock(water, oxygen, food, purify);
                    }
                    else
                    {
                        targets = ConsumableTargetStock.Uniform(keepPerConsumable);
                    }

                    IReadOnlyList<int> lockedIds = HasRemainingBytes(reader, 4)
                        ? ReadIntList(reader, MaxLockedIdEntries)
                        : Array.Empty<int>();

                    message = new QuickDepositRequestMessage(
                        opId,
                        requestedReach,
                        keepPerConsumable,
                        restockEnabled,
                        pullFromProducers,
                        targets,
                        lockedIds);
                    return true;
                }
            }
            catch (Exception)
            {
                return false;
            }
        }

        public static byte[] EncodeResponse(QuickDepositResponseMessage message)
        {
            if (message == null)
            {
                throw new ArgumentNullException(nameof(message));
            }

            using (var ms = new MemoryStream())
            using (var writer = new BinaryWriter(ms, Encoding.UTF8, leaveOpen: true))
            {
                writer.Write(message.OperationId);
                writer.Write((byte)message.Status);
                writer.Write(message.DepositedCount);
                writer.Write(message.DestinationCount);
                writer.Write(message.UnmatchedCount);
                writer.Write(message.ProtectedCount);
                WriteBlockList(writer, message.BlockedByFull);
                WriteBlockList(writer, message.BlockedByBusy);
                writer.Write(message.RestockedCount);
                writer.Write(message.RestockSourceCount);
                writer.Write(message.BackpackFullForRestockCount);
                WriteBlockList(writer, message.RestockedItems);
                WriteBlockList(writer, message.Shortfalls);
                writer.Flush();
                return ms.ToArray();
            }
        }

        public static bool TryDecodeResponse(byte[] payload, out QuickDepositResponseMessage message)
        {
            message = null;
            if (payload == null || payload.Length < 5)
            {
                return false;
            }

            try
            {
                using (var ms = new MemoryStream(payload))
                using (var reader = new BinaryReader(ms, Encoding.UTF8, leaveOpen: true))
                {
                    uint opId = reader.ReadUInt32();
                    var status = (QuickDepositResponseStatus)reader.ReadByte();
                    int deposited = HasRemainingBytes(reader, 4) ? reader.ReadInt32() : 0;
                    int destinations = HasRemainingBytes(reader, 4) ? reader.ReadInt32() : 0;
                    int unmatched = HasRemainingBytes(reader, 4) ? reader.ReadInt32() : 0;
                    int protectedCount = HasRemainingBytes(reader, 4) ? reader.ReadInt32() : 0;
                    IReadOnlyList<ItemBlockCount> blockedFull = HasRemainingBytes(reader, 4) ? ReadBlockList(reader) : Array.Empty<ItemBlockCount>();
                    IReadOnlyList<ItemBlockCount> blockedBusy = HasRemainingBytes(reader, 4) ? ReadBlockList(reader) : Array.Empty<ItemBlockCount>();
                    int restocked = HasRemainingBytes(reader, 4) ? reader.ReadInt32() : 0;
                    int restockSources = HasRemainingBytes(reader, 4) ? reader.ReadInt32() : 0;
                    int backpackFullRestock = HasRemainingBytes(reader, 4) ? reader.ReadInt32() : 0;
                    IReadOnlyList<ItemBlockCount> restockedItems = HasRemainingBytes(reader, 4) ? ReadBlockList(reader) : Array.Empty<ItemBlockCount>();
                    IReadOnlyList<ItemBlockCount> shortfalls = HasRemainingBytes(reader, 4) ? ReadBlockList(reader) : Array.Empty<ItemBlockCount>();

                    message = new QuickDepositResponseMessage(
                        opId,
                        status,
                        deposited,
                        destinations,
                        blockedFull,
                        blockedBusy,
                        unmatched,
                        protectedCount,
                        restocked,
                        restockSources,
                        backpackFullRestock,
                        restockedItems,
                        shortfalls);
                    return true;
                }
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static void WriteBlockList(BinaryWriter writer, IReadOnlyList<ItemBlockCount> list)
        {
            int count = list != null ? Math.Min(list.Count, MaxBlockEntries) : 0;
            writer.Write(count);
            for (int i = 0; i < count; i++)
            {
                ItemBlockCount entry = list[i];
                writer.Write(entry.GroupHash);
                writer.Write(entry.DisplayName ?? string.Empty);
                writer.Write(entry.Count);
            }
        }

        private static IReadOnlyList<ItemBlockCount> ReadBlockList(BinaryReader reader)
        {
            int count = reader.ReadInt32();
            if (count < 0 || count > MaxBlockEntries)
            {
                throw new InvalidDataException("Invalid block list count.");
            }

            var result = new List<ItemBlockCount>(count);
            for (int i = 0; i < count; i++)
            {
                int hash = reader.ReadInt32();
                string name = reader.ReadString();
                int qty = reader.ReadInt32();
                result.Add(new ItemBlockCount(hash, name, qty));
            }

            return result;
        }

        private static void WriteIntList(BinaryWriter writer, IReadOnlyList<int> list, int maxCount)
        {
            int count = list != null ? Math.Min(list.Count, maxCount) : 0;
            writer.Write(count);
            for (int i = 0; i < count; i++)
            {
                writer.Write(list[i]);
            }
        }

        private static IReadOnlyList<int> ReadIntList(BinaryReader reader, int maxCount)
        {
            int count = reader.ReadInt32();
            if (count < 0 || count > maxCount)
            {
                throw new InvalidDataException("Invalid int list count.");
            }

            var result = new List<int>(count);
            for (int i = 0; i < count; i++)
            {
                result.Add(reader.ReadInt32());
            }

            return result;
        }

        private static bool HasRemainingBytes(BinaryReader reader, int minBytes = 1)
        {
            return reader.BaseStream.Length - reader.BaseStream.Position >= minBytes;
        }
    }
}

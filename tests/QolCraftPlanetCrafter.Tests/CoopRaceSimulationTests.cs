using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using QolCraftPlanetCrafter.Logic;

namespace QolCraftPlanetCrafter.Tests
{
    /// <summary>
    /// Simulates one authoritative host and two guests racing for the last locker slot,
    /// delayed replies past timeout, retries, and disconnect/reconnect recovery.
    /// </summary>
    [TestFixture]
    public sealed class CoopRaceSimulationTests
    {
        private const int IronHash = 1001;

        [Test]
        public void TwoGuestsRaceForLastSlot_TotalUnitsConservedAndExactlyOneCommits()
        {
            var host = new SimulatedHost(lockerCapacity: 2, initialLockerItems: new[] { 9001 });
            host.AddPlayer(clientId: 1, backpackWorldObjectIds: new[] { 101, 102 });
            host.AddPlayer(clientId: 2, backpackWorldObjectIds: new[] { 201, 202 });

            var guest1 = new ClientOperationState();
            var guest2 = new ClientOperationState();
            guest1.BeginHandshake(0.0);
            guest2.BeginHandshake(0.0);
            guest1.ApplyHelloAck(new HelloAckMessage(1, "0.1.0", QuickDepositPolicy.Default), "0.1.0");
            guest2.ApplyHelloAck(new HelloAckMessage(1, "0.1.0", QuickDepositPolicy.Default), "0.1.0");

            Assert.That(guest1.TryBeginOperation(1.0, out uint op1), Is.True);
            Assert.That(guest2.TryBeginOperation(1.0, out uint op2), Is.True);

            // Both requests arrive at host in order (guest1 then guest2)
            QuickDepositResponseMessage res1 = host.HandleRequest(1, new QuickDepositRequestMessage(op1, 10f, 1));
            QuickDepositResponseMessage res2 = host.HandleRequest(2, new QuickDepositRequestMessage(op2, 10f, 1));

            Assert.That(guest1.TryCompleteOperation(res1.OperationId), Is.True);
            Assert.That(guest2.TryCompleteOperation(res2.OperationId), Is.True);

            Assert.That(res1.DepositedCount, Is.EqualTo(1));
            Assert.That(res1.BlockedByFull.Sum(b => b.Count), Is.EqualTo(1));

            Assert.That(res2.DepositedCount, Is.EqualTo(0));
            Assert.That(res2.BlockedByFull.Sum(b => b.Count), Is.EqualTo(2));

            // Strict unit conservation: 1 initial + 2 guest1 + 2 guest2 == 5 total unique world objects
            Assert.That(host.TotalUniqueWorldObjects(), Is.EqualTo(5));
            Assert.That(host.LockerItems.Count, Is.EqualTo(2));
            Assert.That(host.Backpacks[1].Count, Is.EqualTo(1));
            Assert.That(host.Backpacks[2].Count, Is.EqualTo(2));
        }

        [Test]
        public void DelayedReplyPastTimeoutAndDisconnectReconnect_RetryDeduplicatesWithoutDoubleCommit()
        {
            var host = new SimulatedHost(lockerCapacity: 5, initialLockerItems: new[] { 9001 });
            host.AddPlayer(clientId: 1, backpackWorldObjectIds: new[] { 101, 102 });

            var guest1 = new ClientOperationState();
            guest1.BeginHandshake(0.0);
            guest1.ApplyHelloAck(new HelloAckMessage(1, "0.1.0", QuickDepositPolicy.Default), "0.1.0");

            Assert.That(guest1.TryBeginOperation(1.0, out uint op1), Is.True);

            // Host commits op1 atomically on server
            QuickDepositResponseMessage committed = host.HandleRequest(1, new QuickDepositRequestMessage(op1, 10f, 1));
            Assert.That(committed.DepositedCount, Is.EqualTo(2));
            Assert.That(host.LockerItems.Count, Is.EqualTo(3));
            Assert.That(host.Backpacks[1].Count, Is.EqualTo(0));

            // Reply is lost in transit; guest times out at t=6.5s and disconnects
            Assert.That(guest1.PollOperationTimeout(6.5), Is.True);
            Assert.That(guest1.HasInFlightOperation, Is.False);
            host.Registry.OnPeerDisconnected(1);
            guest1.ResetSession();

            // Guest reconnects and replays the same operation ID (e.g., delayed duplicate or retry)
            guest1.BeginHandshake(10.0);
            host.Registry.RegisterPeer(1, "0.1.0");
            QuickDepositResponseMessage replayed = host.HandleRequest(1, new QuickDepositRequestMessage(op1, 10f, 1));

            // Host returns cached authoritative response and does NOT mutate inventories again
            Assert.That(replayed.OperationId, Is.EqualTo(op1));
            Assert.That(replayed.DepositedCount, Is.EqualTo(2));
            Assert.That(host.LockerItems.Count, Is.EqualTo(3));
            Assert.That(host.Backpacks[1].Count, Is.EqualTo(0));
            Assert.That(host.TotalUniqueWorldObjects(), Is.EqualTo(3));
        }

        private sealed class SimulatedHost
        {
            public HostPeerRegistry Registry { get; } = new HostPeerRegistry();
            public List<int> LockerItems { get; }
            public int LockerCapacity { get; }
            public Dictionary<ulong, List<int>> Backpacks { get; } = new Dictionary<ulong, List<int>>();

            public SimulatedHost(int lockerCapacity, IEnumerable<int> initialLockerItems)
            {
                LockerCapacity = lockerCapacity;
                LockerItems = new List<int>(initialLockerItems);
            }

            public void AddPlayer(ulong clientId, IEnumerable<int> backpackWorldObjectIds)
            {
                Registry.RegisterPeer(clientId, "0.1.0");
                Backpacks[clientId] = new List<int>(backpackWorldObjectIds);
            }

            public QuickDepositResponseMessage HandleRequest(ulong clientId, QuickDepositRequestMessage request)
            {
                if (Registry.TryGetRecordedResponse(clientId, request.OperationId, out QuickDepositResponseMessage cached))
                {
                    return cached;
                }

                List<int> backpackIds = Backpacks[clientId];
                List<BackpackItemSnapshot> backpackSnapshots = backpackIds
                    .Select(id => new BackpackItemSnapshot(id, IronHash, "Iron", "Iron", false, false, ConsumableReserveKind.None))
                    .ToList();

                var lockerSnapshot = new ContainerSnapshot(
                    inventoryId: 50,
                    worldObjectId: 500,
                    label: "Iron",
                    capacity: LockerCapacity,
                    isPrivate: false,
                    isBusyByOtherPlayer: false,
                    distanceMeters: 3f,
                    itemGroupHashes: Enumerable.Repeat(IronHash, LockerItems.Count).ToList());

                DepositPlanResult plan = DepositPlanner.Plan(
                    backpackSnapshots,
                    new[] { lockerSnapshot },
                    QuickDepositPolicy.Default,
                    new QuickDepositRequestOptions(request.RequestedReachMeters, request.KeepPerConsumableKind));

                foreach (PlannedTransfer transfer in plan.Transfers)
                {
                    Assert.That(backpackIds.Remove(transfer.WorldObjectId), Is.True);
                    LockerItems.Add(transfer.WorldObjectId);
                }

                QuickDepositResponseMessage response = QuickDepositResponseMessage.FromPlan(request.OperationId, plan);
                Registry.RecordResponse(clientId, response);
                return response;
            }

            public int TotalUniqueWorldObjects()
            {
                var set = new HashSet<int>(LockerItems);
                foreach (List<int> bp in Backpacks.Values)
                {
                    foreach (int id in bp)
                    {
                        Assert.That(set.Add(id), Is.True, $"Duplicate WorldObject {id} detected!");
                    }
                }

                return set.Count;
            }
        }
    }
}

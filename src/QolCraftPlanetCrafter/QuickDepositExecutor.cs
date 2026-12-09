using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using HarmonyLib;
using QolCraftPlanetCrafter.Logic;
using SpaceCraft;
using Unity.Netcode;

namespace QolCraftPlanetCrafter
{
    internal static class QuickDepositExecutor
    {
        private static readonly MethodInfo DirtyInventoryMethod =
            AccessTools.Method(typeof(InventoriesHandler), "DirtyInventory", new[] { typeof(int), typeof(ulong), typeof(bool) });

        private static readonly Action<InventoriesHandler, int, ulong, bool> DirtyInventoryDelegate =
            CreateDirtyInventoryDelegate();

        private static int _suppressedDepth;

        public static bool IsSuppressingHooks => _suppressedDepth > 0;

        public static QuickDepositResponseMessage ExecuteOnServer(
            ulong requesterClientId,
            uint operationId,
            QuickDepositPolicy hostPolicy,
            QuickDepositRequestOptions requestOptions,
            string privateTag)
        {
            if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer || InventoriesHandler.Instance == null)
            {
                return new QuickDepositResponseMessage(
                    operationId,
                    QuickDepositResponseStatus.Rejected,
                    0,
                    0,
                    null,
                    null,
                    0,
                    0);
            }

            if (!hostPolicy.Enabled)
            {
                return new QuickDepositResponseMessage(
                    operationId,
                    QuickDepositResponseStatus.DisabledByHost,
                    0,
                    0,
                    null,
                    null,
                    0,
                    0);
            }

            PlayersManager playersManager = Managers.GetManager<PlayersManager>();
            PlayerMainController player = playersManager != null
                ? playersManager.GetOwnedPlayerController(requesterClientId)
                : null;

            if (player == null && requesterClientId == NetworkManager.Singleton.LocalClientId && playersManager != null)
            {
                player = playersManager.GetActivePlayerController();
            }

            Inventory backpack = player != null && player.GetPlayerBackpack() != null
                ? player.GetPlayerBackpack().GetInventory()
                : null;

            if (player == null || backpack == null)
            {
                return new QuickDepositResponseMessage(
                    operationId,
                    QuickDepositResponseStatus.Rejected,
                    0,
                    0,
                    null,
                    null,
                    0,
                    0);
            }

            bool debugLog = Plugin.Settings != null && Plugin.Settings.DebugLogging.Value;
            Stopwatch sw = debugLog ? Stopwatch.StartNew() : null;

            float effectiveReach = DepositPlanner.ResolveEffectiveReach(
                hostPolicy,
                requestOptions != null ? requestOptions.RequestedReachMeters : hostPolicy.MaxReachMeters);

            List<BackpackItemSnapshot> backpackSnapshot = WorldContainerScanner.SnapshotBackpack(backpack);
            List<ContainerSnapshot> containerSnapshots = WorldContainerScanner.ScanAccessibleContainers(
                player,
                requesterClientId,
                effectiveReach,
                hostPolicy.RequireLineOfSight,
                privateTag,
                out ContainerScanStats scanStats);

            DepositPlanResult plan = DepositPlanner.Plan(backpackSnapshot, containerSnapshots, hostPolicy, requestOptions);

            int actualDeposited = 0;
            var touchedInventories = new HashSet<int>();

            _suppressedDepth++;
            try
            {
                for (int i = 0; i < plan.Transfers.Count; i++)
                {
                    PlannedTransfer transfer = plan.Transfers[i];
                    WorldObject wo = WorldObjectsHandler.Instance.GetWorldObjectViaId(transfer.WorldObjectId);
                    Inventory targetInv = InventoriesHandler.Instance.GetInventoryById(transfer.TargetInventoryId);

                    if (wo == null || targetInv == null)
                    {
                        continue;
                    }

                    if (wo.GetIsLockedInInventory() || !backpack.ContainWorldObject(wo))
                    {
                        continue;
                    }

                    if (!targetInv.AddItem(wo))
                    {
                        continue;
                    }

                    backpack.RemoveItem(wo);
                    backpack.PropagateModification(wo, added: false);
                    targetInv.PropagateModification(wo, added: true);

                    actualDeposited++;
                    touchedInventories.Add(targetInv.GetId());
                }

                if (actualDeposited > 0)
                {
                    // Batch native inventory replication: exactly ONE snapshot for the backpack
                    // and ONE snapshot per modified locker.
                    FlushDirtyInventory(backpack.GetId());
                    backpack.RefreshDisplayerContent();

                    foreach (int targetInvId in touchedInventories)
                    {
                        FlushDirtyInventory(targetInvId);
                        Inventory targetInv = InventoriesHandler.Instance.GetInventoryById(targetInvId);
                        targetInv?.RefreshDisplayerContent();
                    }
                }
            }
            finally
            {
                _suppressedDepth--;
            }

            if (debugLog && sw != null)
            {
                sw.Stop();
                Plugin.Log.LogInfo(
                    $"[QuickDeposit] client={requesterClientId} op={operationId} reach={effectiveReach:0.0}m los={hostPolicy.RequireLineOfSight} "
                    + $"worldObjects={scanStats.ConstructedTotal} inRange={scanStats.InRangeCandidates} eligible={scanStats.EligibleNonEmpty} "
                    + $"backpack={backpackSnapshot.Count} deposited={actualDeposited} lockers={touchedInventories.Count} "
                    + $"fullGroups={plan.BlockedByFull.Count} busyGroups={plan.BlockedByBusy.Count} elapsed={sw.Elapsed.TotalMilliseconds:0.00}ms");
            }

            return new QuickDepositResponseMessage(
                operationId,
                QuickDepositResponseStatus.Ok,
                actualDeposited,
                touchedInventories.Count,
                plan.BlockedByFull,
                plan.BlockedByBusy,
                plan.UnmatchedCount,
                plan.ProtectedCount);
        }

        private static Action<InventoriesHandler, int, ulong, bool> CreateDirtyInventoryDelegate()
        {
            if (DirtyInventoryMethod == null)
            {
                return null;
            }

            try
            {
                return (Action<InventoriesHandler, int, ulong, bool>)Delegate.CreateDelegate(
                    typeof(Action<InventoriesHandler, int, ulong, bool>),
                    null,
                    DirtyInventoryMethod);
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static void FlushDirtyInventory(int inventoryId)
        {
            InventoriesHandler instance = InventoriesHandler.Instance;
            if (instance == null)
            {
                return;
            }

            // ignoreEditingClient: true ensures every watcher (including the requesting guest's
            // watched backpack) receives the authoritative snapshot via native DirtyInventoryClientRpc.
            if (DirtyInventoryDelegate != null)
            {
                DirtyInventoryDelegate(instance, inventoryId, 0uL, true);
                return;
            }

            DirtyInventoryMethod?.Invoke(instance, new object[] { inventoryId, 0uL, true });
        }
    }
}

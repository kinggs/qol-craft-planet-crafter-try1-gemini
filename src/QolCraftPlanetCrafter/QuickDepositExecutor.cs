using System.Collections.Generic;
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

            float effectiveReach = DepositPlanner.ResolveEffectiveReach(
                hostPolicy,
                requestOptions != null ? requestOptions.RequestedReachMeters : hostPolicy.MaxReachMeters);

            List<BackpackItemSnapshot> backpackSnapshot = WorldContainerScanner.SnapshotBackpack(backpack);
            List<ContainerSnapshot> containerSnapshots = WorldContainerScanner.ScanAccessibleContainers(
                player,
                requesterClientId,
                effectiveReach,
                hostPolicy.RequireLineOfSight,
                privateTag);

            DepositPlanResult plan = DepositPlanner.Plan(backpackSnapshot, containerSnapshots, hostPolicy, requestOptions);

            if (Plugin.Settings != null && Plugin.Settings.DebugLogging.Value)
            {
                Plugin.Log.LogInfo(
                    $"[QuickDeposit] client={requesterClientId} op={operationId} reach={effectiveReach:0.0}m "
                    + $"backpack={backpackSnapshot.Count} containers={containerSnapshots.Count} "
                    + $"planned={plan.DepositedCount} full={plan.BlockedByFull.Count} busy={plan.BlockedByBusy.Count}");
            }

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

        private static void FlushDirtyInventory(int inventoryId)
        {
            if (DirtyInventoryMethod == null || InventoriesHandler.Instance == null)
            {
                return;
            }

            // ignoreEditingClient: true ensures every watcher (including the requesting guest's
            // watched backpack) receives the authoritative snapshot via native DirtyInventoryClientRpc.
            DirtyInventoryMethod.Invoke(InventoriesHandler.Instance, new object[] { inventoryId, 0uL, true });
        }
    }
}

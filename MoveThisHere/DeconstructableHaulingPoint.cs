using System;
using System.Collections.Generic;
using UnityEngine;
using MoveThisHere.Multiplayer;

namespace MoveThisHere
{
    public class DeconstructableHaulingPoint : Workable
    {

        //modified deconstructable to replace default behavior, this one will deconstruct instantly when given decon order
        //however it won't drop any resources from the building itself, important because it's made of vacuum and this gives an error
        //also drops gas resource in canister form

        private static readonly EventSystem.IntraObjectHandler<DeconstructableHaulingPoint> OnRefreshUserMenuDelegate = new EventSystem.IntraObjectHandler<DeconstructableHaulingPoint>(delegate (DeconstructableHaulingPoint component, object data)
        {
            component.OnRefreshUserMenu(data);
        });
        private static readonly EventSystem.IntraObjectHandler<DeconstructableHaulingPoint> OnDeconstructDelegate = new EventSystem.IntraObjectHandler<DeconstructableHaulingPoint>(delegate (DeconstructableHaulingPoint component, object data)
        {
            component.OnDeconstruct();
        });
        private CellOffset[] placementOffsets
        {
            get
            {
                Building component = GetComponent<Building>();
                if (component != null)
                {
                    return component.Def.PlacementOffsets;
                }

                Debug.Assert(condition: false, "There's some error with MoveThisHere mod that the developer doesn't understand", this);
                return null;

            }
        }

        protected override void OnPrefabInit()
        {
            base.OnPrefabInit();
            Subscribe(493375141, OnRefreshUserMenuDelegate);
            Subscribe(-111137758, OnRefreshUserMenuDelegate);
            Subscribe(-790448070, OnDeconstructDelegate);

            CellOffset[][] table = OffsetGroups.InvertedStandardTable;
            CellOffset[] filter = null;
            CellOffset[][] offsetTable = OffsetGroups.BuildReachabilityTable(placementOffsets, table, filter);
            SetOffsetTable(offsetTable);
            //I really don't know what this celloffset stuff is about, too afraid to delete
            //from original deconstructable class


        }
        protected override void OnSpawn()
        {
            base.OnSpawn();

        }
        public void OnDeconstruct()
        {
            // Multiplayer: the host is authoritative for world changes, because
            // deleting the building also spawns the dropped items.
            switch (MP.Role)
            {
                case SessionRole.Host:
                    HostDeconstructAndBroadcast();
                    break;
                case SessionRole.Client:
                    // Ask the host; the local copy disappears when the host's
                    // broadcast comes back. This keeps item drops single-sourced.
                    HaulingPointNet.RequestDespawn(GetComponent<HaulingPoint>());
                    break;
                default:
                    LocalDeconstruct(dropContents: true);
                    break;
            }
        }

        /// <summary>Host: perform the real removal (with item drop) and tell everyone.</summary>
        internal void HostDeconstructAndBroadcast()
        {
            int cell = Grid.PosToCell(base.gameObject);
            var before = ItemSync.CaptureCell != null ? ItemSync.CaptureCell(cell) : null;
            // Mark the marker as leaving before Unity's deferred Destroy can run
            // OnCleanUp, so the lifecycle clean-up does not produce a second despawn.
            var haulingPoint = GetComponent<HaulingPoint>();
            if (MP.InSession && haulingPoint != null) haulingPoint.Removing = true;
            if (MP.InSession && haulingPoint != null) HaulingPointIndex.Current?.Unregister(haulingPoint);

            LocalDeconstruct(dropContents: true);

            // ONI may merge a dropped stack with an existing one on a later frame.
            // Capture after a short delay so clients receive the host's real result
            // instead of a transient unmerged stack under a different NetId.
            DeferDropBroadcast(cell, before);
        }

        private sealed class PendingDrop
        {
            public int DueFrame;
            public int Cell;
            public List<HaulingPointStoragePacket.Item> Before;
            public List<HaulingPointStoragePacket.Item> LastAfter;
        }

        private static readonly Queue<PendingDrop> pendingDrops = new Queue<PendingDrop>();
        private static DespawnDelayBehaviour delayBehaviour;

        private static void DeferDropBroadcast(int cell, List<HaulingPointStoragePacket.Item> before)
        {
            pendingDrops.Enqueue(new PendingDrop
            {
                DueFrame = Time.frameCount + 2,
                Cell = cell,
                Before = before,
            });
            if (delayBehaviour != null) return;

            var host = new GameObject("MoveThisHere_DespawnDelay");
            UnityEngine.Object.DontDestroyOnLoad(host);
            delayBehaviour = host.AddComponent<DespawnDelayBehaviour>();
        }

        private static bool SameItems(List<HaulingPointStoragePacket.Item> a, List<HaulingPointStoragePacket.Item> b)
        {
            if (a == null || b == null) return ReferenceEquals(a, b);
            if (a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++)
            {
                if (a[i].NetId != b[i].NetId || a[i].Prefab != b[i].Prefab ||
                    Math.Abs(a[i].Mass - b[i].Mass) > 0.001f) return false;
            }
            return true;
        }

        internal static void FlushPendingDrops()
        {
            if (pendingDrops.Count == 0) return;
            if (!MP.InSession || MP.Role != SessionRole.Host || Game.Instance == null || Game.IsQuitting())
            {
                pendingDrops.Clear();
                return;
            }

            int frame = Time.frameCount;
            int count = pendingDrops.Count;
            for (int n = 0; n < count; n++)
            {
                var pending = pendingDrops.Dequeue();
                if (frame < pending.DueFrame)
                {
                    pendingDrops.Enqueue(pending);
                    continue;
                }

                // Wait for ONI's ground stack merge to settle: the first capture can
                // still contain the temporary unmerged stack beside the merged one.
                var after = ItemSync.CaptureCell != null ? ItemSync.CaptureCell(pending.Cell) : null;
                if (!SameItems(pending.LastAfter, after))
                {
                    pending.LastAfter = after;
                    pending.DueFrame = frame + 1;
                    pendingDrops.Enqueue(pending);
                    continue;
                }

                // DropAll has put the real items on the cell; send only what it added or
                // grew, so clients adopt the host's NetIds instead of their local copy.
                var dropped = ItemDropSync.Diff(pending.Before, after);
                HaulingPointNet.BroadcastDespawn(pending.Cell, dropped);
            }
        }

        /// <summary>Client: the host already removed it, so just drop our copy.</summary>
        internal void RemoteDelete()
        {
            LocalDeconstruct(dropContents: false);
        }

        private void LocalDeconstruct(bool dropContents)
        {
            HaulingPoint haulingPoint = GetComponent<HaulingPoint>();
            if (dropContents)
            {
                Storage storage = GetComponent<Storage>();
                bool spill = haulingPoint != null && haulingPoint.willSpill;
                if (storage != null) storage.DropAll(spill, spill); //drop liquids and gasses based on setting
            }

            if (MP.InSession && haulingPoint != null)
            {
                haulingPoint.Removing = true;
                HaulingPointIndex.Current?.Unregister(haulingPoint);
            }
            base.gameObject.DeleteObject(); //goodbye
        }


        private void OnRefreshUserMenu(object data)
        {
            if (!this.HasTag(GameTags.Stored))
            {
                KIconButtonMenu.ButtonInfo button = new KIconButtonMenu.ButtonInfo(
                    "action_deconstruct",
                    STRINGS.BUILDINGS.BUTTONS.HAULINGPOINT.REMOVE,
                    OnDeconstruct,
                    Action.NumActions,
                    null, null, null,
                    STRINGS.BUILDINGS.BUTTONS.HAULINGPOINT.REMOVE_TOOLTIP);
                Game.Instance.userMenu.AddButton(base.gameObject, button, 0f);
                //add deconstruct button
                //I thought about using cancel tool instead, but since it is made through build menu I thought this would be more intuivitive
            }
        }



    }

    internal sealed class DespawnDelayBehaviour : MonoBehaviour
    {
        private void Update() => DeconstructableHaulingPoint.FlushPendingDrops();
    }
}

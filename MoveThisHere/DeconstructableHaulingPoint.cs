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
            HaulingPoint haulingPoint = GetComponent<HaulingPoint>();
            string key = haulingPoint != null ? HaulingPointNet.NameOf(haulingPoint) : string.Empty;

            // ONI Together's cell + layer deconstruct cannot address one of two
            // stacked markers; UpstreamDeconstructPatch replaces it with cell + name
            // on both ends, so this packet is the authoritative removal.
            var before = ItemSync.CaptureCell != null ? ItemSync.CaptureCell(cell) : null;
            LocalDeconstruct(dropContents: true);

            // DropAll has put the real items on the cell; send only what it added or
            // grew, so clients adopt the host's NetIds instead of their local copy
            // (which may have been numbered for a different cell).
            var after = ItemSync.CaptureCell != null ? ItemSync.CaptureCell(cell) : null;
            var dropped = ItemDropSync.Diff(before, after);
            HaulingPointNet.BroadcastDespawn(cell, key, dropped);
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

            if (MP.InSession && haulingPoint != null) haulingPoint.Removing = true;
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
}

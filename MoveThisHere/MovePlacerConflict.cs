using HarmonyLib;
using MoveThisHere.Multiplayer;

namespace MoveThisHere
{
    /// <summary>
    /// Movable.CreateStorageProxy reuses any Storage on MovePlacer. MarkForMove
    /// then requires CancellableMove, which a hauling point doesn't have.
    /// </summary>
    internal static class MovePlacerConflict
    {
        internal static bool HasMoveOrder(int cell)
        {
            var placer = Grid.Objects[cell, (int)ObjectLayer.MovePlacer];
            return placer != null && placer.GetComponent<CancellableMove>() != null;
        }

        internal static bool HasHaulingPoint(int cell)
        {
            if (!Grid.IsValidCell(cell)) return false;

            // The slot is authoritative even before OnSpawn and until deferred
            // destruction. Since 2.6.0 there is at most one marker per cell, but
            // the index check also covers a late deserialized duplicate.
            var placer = Grid.Objects[cell, (int)ObjectLayer.MovePlacer];
            return (placer != null && placer.GetComponent<HaulingPoint>() != null)
                || HaulingPointIndex.Current?.TryAt(cell, out _) == true;
        }

        // The vanilla tool uses this for both the preview and the click.
        [HarmonyPatch(typeof(Movable), nameof(Movable.CanMoveTo), typeof(int))]
        internal static class Preview
        {
            internal static void Postfix(int cell, ref bool __result)
            {
                if (__result && HasHaulingPoint(cell)) __result = false;
            }
        }

        // ONI Together's MoveToLocationToolSyncer calls Movable directly.
        // Stop before CreateStorageProxy or MarkForMove mutates the item.
        [HarmonyPatch(typeof(Movable), nameof(Movable.MoveToLocation), typeof(int))]
        internal static class Move
        {
            internal static bool Prefix(int cell) => !HasHaulingPoint(cell);
        }
    }
}

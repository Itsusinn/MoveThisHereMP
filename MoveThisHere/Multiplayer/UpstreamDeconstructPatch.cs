using System;
using HarmonyLib;
using UnityEngine;

namespace MoveThisHere.Multiplayer
{
	/// <summary>
	/// ONI Together 0.9.1 routes building lifecycle changes through OxySync and no
	/// longer broadcasts DeconstructCompletePacket from BuildingComplete.OnCleanUp.
	/// Two hauling points may share a cell, the MovePlacer slot and the NetId, so
	/// the mod still announces its own clean-up by cell + name. Explicit removal
	/// marks the point as leaving before Unity destroys it, so its deferred cleanup
	/// cannot send a second despawn for a replacement with the same name.
	/// </summary>
	internal static class UpstreamDeconstructPatch
	{
		public static void Apply(Harmony harmony)
		{
			try
			{
				harmony.Patch(AccessTools.Method(typeof(BuildingComplete), "OnCleanUp"),
					prefix: new HarmonyMethod(AccessTools.Method(typeof(UpstreamDeconstructPatch), nameof(AnnounceRemoval))));
				Debug.Log("[MoveThisHere/MP] hauling point clean-up announced by cell + name");
			}
			catch (Exception e)
			{
				Debug.LogWarning("[MoveThisHere/MP] could not announce hauling point removals: " + e);
			}
		}

		/// <summary>Host: announce any hauling-point clean-up with cell + name.</summary>
		public static void AnnounceRemoval(BuildingComplete __instance)
		{
			if (!MP.InSession || MP.Role != SessionRole.Host || __instance == null) return;
			// Tearing down the world (quit, load, hard sync) destroys every marker;
			// those are not removals the clients should act on.
			if (Game.Instance == null || Game.IsQuitting()) return;

			var point = __instance.GetComponent<HaulingPoint>();
			// Explicit removal already sends the drop snapshot. A second, deferred
			// despawn could delete a new marker that just reused the same name.
			if (point == null || point.Removing) return;

			int cell = Grid.PosToCell(__instance.gameObject);
			if (!Grid.IsValidCell(cell)) return;

			HaulingPointNet.BroadcastDespawn(cell, HaulingPointNet.NameOf(point));
		}
	}
}

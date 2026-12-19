using System;
using HarmonyLib;
using UnityEngine;

namespace MoveThisHere.Multiplayer
{
	/// <summary>
	/// ONI Together announces a host-side deconstruction with cell + object layer
	/// (DeconstructCompletePacket), not with the object itself. Two hauling points
	/// may share a cell - and they also share the MovePlacer slot and NetId - so that
	/// packet makes every client delete whichever marker the layer slot holds,
	/// typically the survivor, while this mod's cell + name packet removes the
	/// intended one. Observed 2026-12-07: removing one of two stacked markers
	/// deleted both on the client and left the survivor only on the host.
	///
	/// Two patches make the pair consistent:
	///  * host: announce clean-up by cell + name for external removals (sandbox,
	///    etc.). The marker's own removal path already sends its drop snapshot.
	///  * client: ONI Together's cell + layer packet is skipped whenever the layer
	///    holds a hauling point, because the cell + name packet is authoritative.
	///
	/// Patching ONI Together's own patch method instead does not work: it is invoked
	/// as a Harmony patch, not as an ordinary call, and the detour is bypassed.
	/// </summary>
	internal static class UpstreamDeconstructPatch
	{
		public static void Apply(Harmony harmony)
		{
			try
			{
				harmony.Patch(AccessTools.Method(typeof(BuildingComplete), "OnCleanUp"),
					prefix: new HarmonyMethod(AccessTools.Method(typeof(UpstreamDeconstructPatch), nameof(AnnounceRemoval))));
			}
			catch (Exception e)
			{
				Debug.LogWarning("[MoveThisHere/MP] could not announce hauling point removals: " + e);
			}

			try
			{
				var packetType = AccessTools.TypeByName("ONI_Together.Networking.Packets.Tools.Deconstruct.DeconstructCompletePacket");
				var onDispatched = packetType == null ? null : AccessTools.Method(packetType, "OnDispatched");
				if (onDispatched == null)
				{
					Debug.LogWarning("[MoveThisHere/MP] DeconstructCompletePacket not found - stacked removal may desync");
					return;
				}

				harmony.Patch(onDispatched, prefix: new HarmonyMethod(
					AccessTools.Method(typeof(UpstreamDeconstructPatch), nameof(SkipForHaulingPoint))));
				Debug.Log("[MoveThisHere/MP] deconstruct broadcasts addressed by cell + name for hauling points");
			}
			catch (Exception e)
			{
				Debug.LogWarning("[MoveThisHere/MP] could not filter the deconstruct broadcast: " + e);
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

		/// <summary>
		/// Client: drop ONI Together's cell + layer deconstruct for a cell whose
		/// MovePlacer slot holds a hauling point; its cell + name packet arrives too.
		/// </summary>
		public static bool SkipForHaulingPoint(object __instance)
		{
			try
			{
				var traverse = Traverse.Create(__instance);
				int cell = traverse.Field("Cell").GetValue<int>();
				int layer = traverse.Field("ObjectLayer").GetValue<int>();
				if (layer != (int)ObjectLayer.MovePlacer || !Grid.IsValidCell(cell)) return true;

				var go = Grid.Objects[cell, layer];
				if (go == null || go.GetComponent<HaulingPoint>() == null) return true;

				return false;
			}
			catch (Exception e)
			{
				Debug.LogWarning("[MoveThisHere/MP] deconstruct filter failed, applying upstream packet: " + e);
				return true;
			}
		}
	}
}

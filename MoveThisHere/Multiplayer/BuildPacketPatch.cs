using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace MoveThisHere.Multiplayer
{
	/// <summary>
	/// ONI Together mirrors a placement with its own BuildPacket. On the receiving
	/// side it validates the cell (IsValidBuildLocation / IsValidPlaceLocation)
	/// before calling BuildingDef.Build, which rejects a hauling point that shares
	/// a cell with a vanilla building - even though this mod explicitly allows it.
	///
	/// We take that packet over for HaulingPoint only: build it here, with the
	/// same call the mod's own BuildingDef.Instantiate patch uses, and skip ONI
	/// Together's validated path.
	///
	/// This is a soft dependency in the literal sense: the target type is resolved
	/// by name at runtime and the patch is installed manually, so if ONI Together
	/// renames or moves BuildPacket the mod still loads and simply falls back to
	/// ONI Together's own behaviour.
	/// </summary>
	internal static class BuildPacketPatch
	{
		private const string BuildPacketTypeName = "ONI_Together.Networking.Packets.Tools.Build.BuildPacket";

		public static void Apply(Harmony harmony)
		{
			try
			{
				Type packetType = AccessTools.TypeByName(BuildPacketTypeName);
				if (packetType == null)
				{
					Debug.LogWarning("[MoveThisHere/MP] " + BuildPacketTypeName + " not found - leaving placement to ONI Together");
					return;
				}

				var target = AccessTools.Method(packetType, "OnDispatched");
				if (target == null)
				{
					Debug.LogWarning("[MoveThisHere/MP] BuildPacket.OnDispatched not found - leaving placement to ONI Together");
					return;
				}

				harmony.Patch(target, prefix: new HarmonyMethod(
					AccessTools.Method(typeof(BuildPacketPatch), nameof(Prefix))));
				Debug.Log("[MoveThisHere/MP] BuildPacket placement patch installed");
			}
			catch (Exception e)
			{
				Debug.LogWarning("[MoveThisHere/MP] could not patch BuildPacket: " + e);
			}
		}

		/// <summary>
		/// Returns false for hauling points (we built it), true to let ONI Together
		/// handle every other building.
		/// </summary>
		public static bool Prefix(object __instance)
		{
			bool built = false;
			try
			{
				var traverse = Traverse.Create(__instance);

				string prefabId = traverse.Field("PrefabID").GetValue<string>();
				if (prefabId != HaulingPointConfig.Id) return true;

				int cell = traverse.Field("Cell").GetValue<int>();
				var orientation = traverse.Field("Orientation").GetValue<Orientation>();

				if (!Grid.IsValidCell(cell)) return false;

				// Same rule as the mod's own placement patch: never inside solid
				// tiles, but a cell occupied by another building is fine.
				if (Grid.Solid[cell]) return false;

				BuildingDef def = Assets.GetBuildingDef(prefabId);
				if (def == null) return true;

				var elements = new List<Tag> { TagManager.Create("Vacuum") };
				def.Build(cell, orientation, null, elements, 293.15f, "DEFAULT_FACADE",
					playsound: false, GameClock.Instance.GetTime());
				built = true;

				return false;
			}
			catch (Exception e)
			{
				Debug.LogWarning("[MoveThisHere/MP] hauling point build failed: " + e);
				// If we already built it, do not let ONI Together build a second one.
				return !built;
			}
		}
	}
}

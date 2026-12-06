using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace MoveThisHere.Multiplayer
{
	/// <summary>
	/// Tracks whether TryBuild created a hauling point, then filters ONI Together's
	/// BuildPacket sender. The instant-build flag is scoped to packet creation so
	/// it cannot change which path the local BuildTool uses.
	/// </summary>
	[HarmonyPatch]
	internal static class BuildTool_HaulingPointPlacement_Patch
	{
		private static Placement current;

		internal readonly struct Placement
		{
			public readonly BuildTool Tool;
			public readonly int Cell;
			public readonly GameObject Previous;

			public Placement(BuildTool tool, int cell, GameObject previous)
			{
				Tool = tool;
				Cell = cell;
				Previous = previous;
			}
		}

		private static MethodBase TargetMethod()
		{
			return AccessTools.Method(typeof(BuildTool), "TryBuild", new[] { typeof(int) });
		}

		internal static void Prefix(BuildTool __instance, int cell, BuildingDef ___def, out Placement __state)
		{
			__state = current;
			current = default;
			if (!MP.InSession) return;
			if (__instance == null || ___def == null) return;
			if (___def.PrefabID != HaulingPointConfig.Id) return;

			current = new Placement(__instance, cell, MarkerAt(cell));
		}

		internal static void Finalizer(Placement __state)
		{
			current = __state;
		}

		private static GameObject MarkerAt(int cell)
		{
			return Grid.IsValidCell(cell) ? Grid.Objects[cell, (int)ObjectLayer.MovePlacer] : null;
		}

		public static void PatchMultiplayerPostfix(Harmony harmony)
		{
			try
			{
				var patch = AccessTools.TypeByName("ONI_Together.Patches.ToolPatches.Build.BuildToolPatch");
				var postfix = patch == null ? null : AccessTools.Method(patch, "Postfix", new[] { typeof(BuildTool), typeof(int) });
				if (postfix == null)
				{
					Debug.LogWarning("[MoveThisHere/MP] BuildTool postfix not found - leaving placement to ONI Together");
					return;
				}

				var patchType = typeof(BuildTool_HaulingPointPlacement_Patch);
				harmony.Patch(postfix,
					prefix: new HarmonyMethod(AccessTools.Method(patchType, nameof(BeforeMultiplayerPostfix))),
					finalizer: new HarmonyMethod(AccessTools.Method(patchType, nameof(AfterMultiplayerPostfix))));
			}
			catch (System.Exception e)
			{
				Debug.LogWarning("[MoveThisHere/MP] could not filter outgoing placements: " + e);
			}
		}

		public static bool BeforeMultiplayerPostfix(BuildTool __0, int __1, out bool? __state)
		{
			__state = null;
			if (current.Tool == null || current.Tool != __0 || current.Cell != __1) return true;

			// TryBuild is void and also returns normally on rejected or repeated
			// input. BuildingDef.Build installs a new object on MovePlacer on success.
			var placed = MarkerAt(__1);
			if (placed == null || placed == current.Previous || placed.GetComponent<HaulingPoint>() == null) return false;

			__state = DebugHandler.InstantBuildMode;
			DebugHandler.InstantBuildMode = true;
			return true;
		}

		public static void AfterMultiplayerPostfix(bool? __state)
		{
			if (__state.HasValue) DebugHandler.InstantBuildMode = __state.Value;
		}
	}
}

using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace MoveThisHere.Multiplayer
{
	/// <summary>
	/// Tracks whether one BuildTool.TryBuild call actually placed something, then
	/// filters ONI Together's BuildPacket sender.
	///
	/// TryBuild runs again on every drag event and returns immediately when the
	/// cell and orientation match lastDragCell/lastDragOrientation. ONI Together's
	/// postfix sent a BuildPacket for those no-op calls too, so the receiving peer
	/// stacked duplicate blueprints on the cell. A call placed something when
	/// BuildingDef.Instantiate created an object during it (queued builds and tile
	/// replacements) or the def's ObjectLayer/ReplacementLayer grid slot changed
	/// (instant builds, including hauling points built by this mod).
	///
	/// The instant-build flag is scoped to packet creation for hauling points so
	/// it cannot change which path the local BuildTool uses.
	/// </summary>
	[HarmonyPatch]
	internal static class BuildTool_HaulingPointPlacement_Patch
	{
		private static Placement current;
		private static bool tracking;
		private static int instantiated;

		internal readonly struct Placement
		{
			public readonly BuildTool Tool;
			public readonly int Cell;
			public readonly BuildingDef Def;
			public readonly GameObject OnLayer;
			public readonly GameObject OnReplacementLayer;

			public Placement(BuildTool tool, int cell, BuildingDef def, GameObject onLayer, GameObject onReplacementLayer)
			{
				Tool = tool;
				Cell = cell;
				Def = def;
				OnLayer = onLayer;
				OnReplacementLayer = onReplacementLayer;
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
			tracking = false;
			instantiated = 0;
			if (!MP.InSession) return;
			if (__instance == null || ___def == null || !Grid.IsValidCell(cell)) return;

			current = new Placement(__instance, cell, ___def, LayerAt(___def, cell),
				ReplacementAt(___def, cell));
			tracking = true;
		}

		internal static void Finalizer(Placement __state)
		{
			current = __state;
			tracking = false;
			instantiated = 0;
		}

		/// <summary>Called by the BuildingDef.Instantiate postfix while TryBuild runs.</summary>
		internal static void NoteInstantiated()
		{
			if (tracking) instantiated++;
		}

		private static GameObject LayerAt(BuildingDef def, int cell)
		{
			int layer = (int)def.ObjectLayer;
			return layer >= 0 && layer < (int)ObjectLayer.NumLayers && Grid.IsValidCell(cell) ? Grid.Objects[cell, layer] : null;
		}

		private static GameObject ReplacementAt(BuildingDef def, int cell)
		{
			if (def.ReplacementLayer == ObjectLayer.NumLayers) return null;
			int layer = (int)def.ReplacementLayer;
			return layer >= 0 && layer < (int)ObjectLayer.NumLayers && Grid.IsValidCell(cell) ? Grid.Objects[cell, layer] : null;
		}

		private static bool GridChanged(Placement placement)
		{
			GameObject onLayer = LayerAt(placement.Def, placement.Cell);
			if (onLayer != null && onLayer != placement.OnLayer) return true;

			GameObject onReplacement = ReplacementAt(placement.Def, placement.Cell);
			return onReplacement != null && onReplacement != placement.OnReplacementLayer;
		}

		public static void PatchMultiplayerPostfix(Harmony harmony)
		{
			try
			{
				var patch = AccessTools.TypeByName("ONI_Together.Patches.ToolPatches.Build.BuildToolPatch");
				var postfix = patch == null ? null : FindPostfix(patch);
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

		private static MethodInfo FindPostfix(System.Type patch)
		{
			// Upstream 0.8.1/0.8.2 declare Postfix(BuildTool, int). A proposed
			// upstream drag fix adds a snapshot state parameter, so match the
			// first two parameters instead of requiring the exact signature.
			foreach (var method in patch.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
			{
				if (method.Name != "Postfix") continue;
				var parameters = method.GetParameters();
				if (parameters.Length >= 2
					&& parameters[0].ParameterType == typeof(BuildTool)
					&& parameters[1].ParameterType == typeof(int))
					return method;
			}
			return null;
		}

		public static bool BeforeMultiplayerPostfix(BuildTool __0, int __1, out bool? __state)
		{
			__state = null;
			if (current.Tool == null || current.Tool != __0 || current.Cell != __1) return true;

			// TryBuild is void and also returns normally on rejected or repeated
			// input. Instantiate or a changed grid slot is the only reliable sign
			// that this call placed something.
			bool placed = instantiated > 0 || GridChanged(current);
			if (!placed) return false;

			if (current.Def.PrefabID != HaulingPointConfig.Id) return true;

			// BuildingDef.Build installs a new object on MovePlacer on success.
			// Keep the extra identity guard for hauling points.
			var marker = LayerAt(current.Def, current.Cell);
			if (marker == null || marker == current.OnLayer || marker.GetComponent<HaulingPoint>() == null) return false;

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

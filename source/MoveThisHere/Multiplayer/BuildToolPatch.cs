using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace MoveThisHere.Multiplayer
{
	/// <summary>
	/// A hauling point is built by calling BuildingDef.Build directly (see
	/// MoveThisHere_Patch.BuildingDef_Instantiate_Patch), so it never goes through
	/// the vanilla construction job.
	///
	/// ONI Together mirrors build placement with a BuildPacket that carries an
	/// "InstantBuild" flag read from DebugHandler.InstantBuildMode at the end of
	/// BuildTool.TryBuild. Without this patch the flag is false, so every other
	/// peer would place a *construction site* instead of the finished marker.
	///
	/// We only flip the flag for the duration of the TryBuild call and restore it
	/// in a Finalizer (Finalizers run after every prefix/postfix from every patch
	/// owner, regardless of load order - a plain Postfix could restore the flag
	/// before ONI Together's own Postfix reads it).
	///
	/// This mirrors the idiom ONI Together itself uses for utility buildings
	/// (see UtilityBuildPacket).
	/// </summary>
	[HarmonyPatch]
	internal static class BuildTool_InstantBuildForHaulingPoint_Patch
	{
		private static bool _savedInstantBuild;
		private static bool _active;

		private static MethodBase TargetMethod()
		{
			return AccessTools.Method(typeof(BuildTool), "TryBuild", new[] { typeof(int) });
		}

		public static void Prefix(BuildTool __instance, BuildingDef ___def)
		{
			if (!MP.InSession) return;
			if (__instance == null || ___def == null) return;
			if (___def.PrefabID != HaulingPointConfig.Id) return;

			_savedInstantBuild = DebugHandler.InstantBuildMode;
			_active = true;
			DebugHandler.InstantBuildMode = true;
		}

		public static void Finalizer()
		{
			if (!_active) return;
			_active = false;
			DebugHandler.InstantBuildMode = _savedInstantBuild;
		}
	}
}

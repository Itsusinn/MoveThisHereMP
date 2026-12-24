using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace MoveThisHere.Multiplayer
{
	/// <summary>
	/// ONI Together 0.9.1-alpha records every BuildingComplete by (world, cell,
	/// object layer). Hauling points share MovePlacer and may stack on a cell, so
	/// upstream lifecycle records cannot address them individually and a lifecycle
	/// removal could delete the surviving sibling. Keep them out of that tracker;
	/// MoveThisHere syncs marker spawns, state, contents and removals itself.
	/// </summary>
	internal static class UpstreamLifecyclePatch
	{
		private const string ApplierTypeName =
			"ONI_Together.Networking.OxySync.Building.BuildingLifecycleApplier";
		private const string SyncerTypeName =
			"ONI_Together.Networking.OxySync.Building.BuildingLifecycleSyncer";

		public static void Apply(Harmony harmony)
		{
			try
			{
				var applier = AccessTools.TypeByName(ApplierTypeName);
				var register = applier?.GetMethod("RegisterBuildingInternal",
					BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null,
					new[] { typeof(GameObject), typeof(bool) }, null);
				var syncer = AccessTools.TypeByName(SyncerTypeName);
				var changed = syncer?.GetMethod("NotifyObjectChanged",
					BindingFlags.Static | BindingFlags.Public, null, new[] { typeof(GameObject) }, null);
				var registered = syncer?.GetMethod("NotifyObjectRegistered",
					BindingFlags.Static | BindingFlags.Public, null, new[] { typeof(GameObject) }, null);

				if (register == null)
					throw new MissingMethodException(ApplierTypeName, "RegisterBuildingInternal(GameObject, bool)");
				if (changed == null || registered == null)
					throw new MissingMethodException(SyncerTypeName, "NotifyObjectChanged/NotifyObjectRegistered");

				var patch = typeof(UpstreamLifecyclePatch);
				harmony.Patch(register, prefix: new HarmonyMethod(patch, nameof(SkipRegister)));
				harmony.Patch(changed, prefix: new HarmonyMethod(patch, nameof(SkipMarker)));
				harmony.Patch(registered, prefix: new HarmonyMethod(patch, nameof(SkipMarker)));
				Debug.Log("[MoveThisHere/MP] hauling points excluded from ONI Together building lifecycle");
			}
			catch (Exception e)
			{
				Debug.LogWarning("[MoveThisHere/MP] could not exclude markers from building lifecycle: " + e);
			}
		}

		public static bool SkipRegister(GameObject go, ref bool __result)
		{
			if (go == null || go.GetComponent<HaulingPoint>() == null) return true;
			__result = false;
			return false;
		}

		public static bool SkipMarker(GameObject go)
		{
			return go == null || go.GetComponent<HaulingPoint>() == null;
		}
	}
}

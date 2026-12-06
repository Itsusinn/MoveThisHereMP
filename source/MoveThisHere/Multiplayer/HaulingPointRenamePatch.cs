using System;
using HarmonyLib;
using UnityEngine;

namespace MoveThisHere.Multiplayer
{
	internal static class HaulingPointRenamePatch
	{
		private static bool installed;

		public static void Apply(Harmony harmony)
		{
			try
			{
				var oniPatch = AccessTools.TypeByName(
					"ONI_Together.Patches.World.Buildings.UserNameablePatch+UserNameable_SetName_Patch");
				var postfix = oniPatch == null ? null : AccessTools.Method(oniPatch, "Postfix");
				if (postfix == null)
				{
					Debug.LogWarning("[MoveThisHere/MP] ONI Together rename handler not found");
					return;
				}

				var patch = typeof(HaulingPointRenamePatch);
				harmony.Patch(postfix, prefix: new HarmonyMethod(patch, nameof(BeforeMultiplayerRename)));
				harmony.Patch(AccessTools.Method(typeof(UserNameable), nameof(UserNameable.SetName)),
					prefix: new HarmonyMethod(patch, nameof(BeforeSetName)));
				installed = true;
			}
			catch (Exception e)
			{
				Debug.LogWarning("[MoveThisHere/MP] could not patch rename handling: " + e);
			}
		}

		public static bool BeforeMultiplayerRename(UserNameable __0)
		{
			// ONI Together can give stacked buildings the same network ID. A
			// generic name-change packet could therefore rename the wrong one.
			return !installed || __0.GetComponent<HaulingPoint>() == null;
		}

		public static bool BeforeSetName(UserNameable __instance, string name)
		{
			if (!installed || !MP.InSession || MP.Applying) return true;
			var point = __instance.GetComponent<HaulingPoint>();
			if (point == null) return true;

			HaulingPointNet.RequestRename(point, name);
			return false;
		}

		internal static void SetLocalName(UserNameable named, string name)
		{
			bool wasApplying = MP.Applying;
			MP.Applying = true;
			try { named.SetName(name); }
			finally { MP.Applying = wasApplying; }
		}
	}
}

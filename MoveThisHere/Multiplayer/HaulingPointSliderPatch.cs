using System;
using HarmonyLib;
using UnityEngine;

namespace MoveThisHere.Multiplayer
{
	/// <summary>
	/// Keeps ONI Together 0.9.1-alpha's native capacity slider sync working for the
	/// hauling point while preventing a stale shared-slider callback from writing a
	/// removed marker.
	///
	/// ONI Together's SingleSliderSideScreen postfix re-adds its release callback on
	/// every SetTarget without removing the previous one (OniMutiplayerPatch clears
	/// those on rebind). When a marker is removed, a later release of the shared
	/// slider still fires for the old target name. This prefix only drops a release
	/// whose target is a hauling point that is already leaving or has no valid
	/// cell; live markers and every other building keep ONI Together's native send.
	/// The native send is the only capacity writer since 2.6.0.
	/// </summary>
	internal static class HaulingPointSliderPatch
	{
		private const string SliderPatchTypeName =
			"ONI_Together.Patches.World.SideScreen.SingleSliderSideScreen_SetTarget_Patch";

		public static void Apply(Harmony harmony)
		{
			try
			{
				Type patchType = AccessTools.TypeByName(SliderPatchTypeName);
				var send = patchType == null
					? null
					: AccessTools.Method(patchType, "Send", new[] { typeof(GameObject), typeof(float), typeof(int) });
				if (send == null)
				{
					Debug.LogWarning("[MoveThisHere/MP] ONI Together's slider send not found - falling back to native capacity sync");
					return;
				}

				harmony.Patch(send, prefix: new HarmonyMethod(typeof(HaulingPointSliderPatch), nameof(Prefix)));
				Debug.Log("[MoveThisHere/MP] stale slider releases for removed hauling points suppressed");
			}
			catch (Exception e)
			{
				Debug.LogWarning("[MoveThisHere/MP] could not suppress stale slider releases: " + e);
			}
		}

		/// <summary>
		/// False only for a hauling point that is leaving or no longer has a valid
		/// cell. Live markers and all other buildings keep ONI Together's send.
		/// </summary>
		public static bool Prefix(GameObject __0)
		{
			if (__0 == null) return true;
			var point = __0.GetComponent<HaulingPoint>();
			if (point == null) return true;
			if (point.Removing) return false;
			return Grid.IsValidCell(Grid.PosToCell(point));
		}
	}
}

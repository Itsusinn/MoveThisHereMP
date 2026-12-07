using System;
using HarmonyLib;
using UnityEngine;

namespace MoveThisHere.Multiplayer
{
	/// <summary>
	/// ONI Together also mirrors the capacity slider through its generic
	/// SingleSliderSideScreen hook: releasing the slider sends a BuildingConfigPacket
	/// ("Slider") which SliderControlHandler applies by calling
	/// ISingleSliderControl.SetSliderValue. HaulingPointStatePacket already carries
	/// capacity, so that path is a second writer for the same field - and a broken one:
	/// the hook is re-installed on every SetTarget without removing the previous
	/// delegate (UnityEvent.Remove compares the closure object), so one release sends
	/// one packet per target the shared slider ever showed (2, then 20 in the log),
	/// and stale hooks whose marker was already removed log
	/// "Target is null on SliderPatch->ShouldRoundValue". A stale hook also sends the
	/// current slider value for its old target, which can write another marker's
	/// capacity.
	///
	/// HaulingPointStatePacket stays the single, host-authoritative writer; only the
	/// generic send for hauling points is suppressed. Every other building keeps ONI
	/// Together's behaviour. The target is resolved by name, so a renamed hook only
	/// logs a warning and falls back to the duplicate path.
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
					Debug.LogWarning("[MoveThisHere/MP] ONI Together's slider send not found - leaving the generic capacity sync enabled");
					return;
				}

				harmony.Patch(send, prefix: new HarmonyMethod(typeof(HaulingPointSliderPatch), nameof(Prefix)));
				Debug.Log("[MoveThisHere/MP] generic slider sync suppressed for hauling points");
			}
			catch (Exception e)
			{
				Debug.LogWarning("[MoveThisHere/MP] could not suppress the generic slider sync: " + e);
			}
		}

		/// <summary>
		/// False for hauling points (our state packet covers them), true for every
		/// other building.
		/// </summary>
		public static bool Prefix(GameObject __0)
		{
			return __0 == null || __0.GetComponent<HaulingPoint>() == null;
		}
	}
}

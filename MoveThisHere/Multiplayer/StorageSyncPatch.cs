using HarmonyLib;
using UnityEngine;

namespace MoveThisHere.Multiplayer
{
	/// <summary>
	/// Host-side half of the contents sync: every store or removal on a hauling point's
	/// storage broadcasts the marker's whole contents. ONI Together's per-item packet is
	/// not usable for this (it is addressed by item NetId and arrives before the item's
	/// spawn packet, so receivers drop it - AGENTS.md §7.3).
	///
	/// On a client a local store cannot happen from normal play (duplicants run on the
	/// host); if one does, ask the host so its authoritative contents replace the local
	/// ones.
	/// </summary>
	internal static class StorageSyncPatch
	{
		[HarmonyPatch(typeof(Storage), nameof(Storage.Store), new[] { typeof(GameObject), typeof(bool), typeof(bool), typeof(bool), typeof(bool) })]
		public static class StorePatch
		{
			public static void Postfix(Storage __instance, bool is_deserializing)
			{
				if (is_deserializing || MP.Applying) return;
				Notify(__instance);
			}
		}

		[HarmonyPatch(typeof(Storage), nameof(Storage.Remove))]
		public static class RemovePatch
		{
			public static void Postfix(Storage __instance)
			{
				if (MP.Applying) return;
				Notify(__instance);
			}
		}

		private static void Notify(Storage storage)
		{
			if (!MP.InSession || storage == null) return;

			var point = storage.GetComponent<HaulingPoint>();
			if (point == null) return;

			if (MP.Role == SessionRole.Host)
			{
				HaulingPointNet.SendStorage(point);
				return;
			}

			if (MP.Role == SessionRole.Client) HaulingPointNet.RequestStorage(point);
		}
	}
}

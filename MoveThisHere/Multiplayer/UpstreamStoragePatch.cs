using System;
using HarmonyLib;
using ONI_Together_API.Networking;
using UnityEngine;

namespace MoveThisHere.Multiplayer
{
	/// <summary>
	/// ONI Together's StorageItemPacket is addressed by item NetId and can arrive
	/// before that item's spawn packet, in which case the receiver queues it for a
	/// removal that never happens (AGENTS.md §7.3). <see cref="HaulingPointStoragePacket"/>
	/// owns the contents of these markers, so the per-item packet is skipped for them
	/// instead of double-adding or logging a pending removal.
	/// </summary>
	internal static class UpstreamStoragePatch
	{
		public static void Apply(Harmony harmony)
		{
			try
			{
				var packetType = AccessTools.TypeByName("ONI_Together.Networking.Packets.World.StorageItemPacket");
				var onDispatched = packetType == null ? null : AccessTools.Method(packetType, "OnDispatched");
				if (onDispatched == null)
				{
					Debug.LogWarning("[MoveThisHere/MP] StorageItemPacket not found - stored contents stay per-peer");
					return;
				}

				harmony.Patch(onDispatched, prefix: new HarmonyMethod(
					AccessTools.Method(typeof(UpstreamStoragePatch), nameof(SkipForHaulingPoint))));
				Debug.Log("[MoveThisHere/MP] stored contents synced by cell + name for hauling points");
			}
			catch (Exception e)
			{
				Debug.LogWarning("[MoveThisHere/MP] could not filter StorageItemPacket: " + e);
			}
		}

		public static bool SkipForHaulingPoint(object __instance)
		{
			try
			{
				int storageNetId = Traverse.Create(__instance).Field("StorageNetId").GetValue<int>();
				if (storageNetId == 0) return true;

				if (!NetworkIdentityRegistryAPI.TryGetComponent<Storage>(storageNetId, out var storage) || storage == null)
					return true;

				return storage.GetComponent<HaulingPoint>() == null;
			}
			catch (Exception e)
			{
				Debug.LogWarning("[MoveThisHere/MP] StorageItemPacket filter failed, applying upstream packet: " + e);
				return true;
			}
		}
	}
}

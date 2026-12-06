using System;
using System.Collections.Generic;
using ONI_Together.Networking;
using ONI_Together_API.Networking;
using UnityEngine;

namespace MoveThisHere.Multiplayer
{
	/// <summary>
	/// Send/apply helpers for the hauling point packets.
	///
	/// Authority model:
	///  * settings - whoever changes them sends; the host relays to the others.
	///  * removal  - the host performs it (drop + delete) and tells the clients;
	///               a client only asks the host to do it, so item drops are
	///               spawned exactly once, on the host.
	/// </summary>
	internal static class HaulingPointNet
	{
		private const float RequestCooldown = 1f;
		private static readonly Dictionary<int, float> LastRequestAt = new Dictionary<int, float>();

		public static string NameOf(HaulingPoint point)
		{
			var named = point.GetComponent<UserNameable>();
			return named != null ? (named.savedName ?? string.Empty) : string.Empty;
		}

		public static HaulingPoint Find(int cell, string key)
		{
			if (!Grid.IsValidCell(cell)) return null;

			var all = UnityEngine.Object.FindObjectsOfType<HaulingPoint>();
			HaulingPoint fallback = null;
			foreach (var candidate in all)
			{
				if (candidate == null) continue;
				if (Grid.PosToCell(candidate) != cell) continue;

				if (fallback == null) fallback = candidate;
				if (string.IsNullOrEmpty(key)) return candidate;
				if (NameOf(candidate) == key) return candidate;
			}
			return fallback;
		}

		public static void SendState(HaulingPoint point)
		{
			if (!MP.InSession || MP.Applying || point == null) return;

			var packet = new HaulingPointStatePacket
			{
				Cell = Grid.PosToCell(point),
				Key = NameOf(point),
				Sender = MP.LocalId
			};
			point.WriteNetworkState(packet);

			try
			{
				if (MP.IsHost) PacketSenderAPI.SendToAllClients(packet, PacketSendMode.Reliable);
				else PacketSenderAPI.SendToHost(packet, PacketSendMode.Reliable);
			}
			catch (Exception e) { Debug.LogWarning("[MoveThisHere/MP] SendState failed: " + e); }
		}

		public static void ApplyState(HaulingPointStatePacket packet)
		{
			if (!MP.InSession) return;

			var point = Find(packet.Cell, packet.Key);
			if (point == null) return;

			MP.Applying = true;
			try { point.ApplyNetworkState(packet.Capacity, packet.SelfDestruct, packet.Spill, packet.AllowBottle); }
			finally { MP.Applying = false; }

			// Host is the hub: forward a client's change to the other clients.
			if (MP.IsHost && packet.Sender != MP.LocalId)
			{
				try
				{
					var excluded = packet.Sender == 0UL
						? new HashSet<ulong>()
						: new HashSet<ulong> { packet.Sender };
					PacketSenderAPI.SendToAllExcluding(packet, excluded, PacketSendMode.Reliable);
				}
				catch (Exception e) { Debug.LogWarning("[MoveThisHere/MP] relay state failed: " + e); }
			}
		}

		/// <summary>Client side: ask the host to remove it, do nothing locally yet.</summary>
		public static void RequestDespawn(HaulingPoint point)
		{
			if (!MP.InSession || point == null) return;

			int cell = Grid.PosToCell(point);
			float now = Time.unscaledTime;
			if (LastRequestAt.TryGetValue(cell, out float last) && now - last < RequestCooldown) return;
			LastRequestAt[cell] = now;

			var packet = new HaulingPointDespawnPacket
			{
				Cell = cell,
				Key = NameOf(point),
				Sender = MP.LocalId,
				Request = true
			};

			try { PacketSenderAPI.SendToHost(packet, PacketSendMode.Reliable); }
			catch (Exception e) { Debug.LogWarning("[MoveThisHere/MP] RequestDespawn failed: " + e); }
		}

		/// <summary>Host side: tell every client the building is gone.</summary>
		public static void BroadcastDespawn(int cell, string key)
		{
			if (!MP.InSession) return;

			var packet = new HaulingPointDespawnPacket
			{
				Cell = cell,
				Key = key ?? string.Empty,
				Sender = MP.LocalId,
				Request = false
			};

			try { PacketSenderAPI.SendToAllClients(packet, PacketSendMode.Reliable); }
			catch (Exception e) { Debug.LogWarning("[MoveThisHere/MP] BroadcastDespawn failed: " + e); }
		}

		public static void ApplyDespawn(HaulingPointDespawnPacket packet)
		{
			if (!MP.InSession) return;

			if (packet.Request)
			{
				// Only the host acts on a request.
				if (!MP.IsHost) return;

				var requested = Find(packet.Cell, packet.Key);
				if (requested == null)
				{
					// The host no longer has it either - make sure the clients drop
					// their copy instead of keeping a ghost forever.
					BroadcastDespawn(packet.Cell, packet.Key);
					return;
				}

				var deconstructable = requested.GetComponent<DeconstructableHaulingPoint>();
				if (deconstructable != null) deconstructable.HostDeconstructAndBroadcast();
				return;
			}

			var point = Find(packet.Cell, packet.Key);
			if (point == null) return;

			var remote = point.GetComponent<DeconstructableHaulingPoint>();
			if (remote != null) remote.RemoteDelete();
		}
	}
}

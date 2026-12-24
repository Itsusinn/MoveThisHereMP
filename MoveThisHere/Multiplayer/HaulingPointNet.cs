using System;
using System.Collections.Generic;
using HarmonyLib;
using ONI_Together.Networking;
using ONI_Together_API.Networking;
using UnityEngine;

namespace MoveThisHere.Multiplayer
{
	/// <summary>
	/// ONI Together 0.9.1-alpha syncs a hauling point's capacity through its
	/// SingleSliderSideScreen hook: releasing the slider sends a BuildingConfigPacket
	/// ("Slider"), SliderControlHandler applies it with ISingleSliderControl.SetSliderValue.
	/// Since 2.6.0 this is the only capacity writer. The upstream hook reads the
	/// shared KSlider before it checks its captured target, so a stale callback left
	/// on a reused screen would send the current slider value to a removed target.
	/// RefreshSideScreenForRemoteCapacity re-selects an open panel when the host
	/// applies a remote value (e.g. the client's own release), keeping the displayed
	/// slider and input in step with the model.
	/// </summary>
	internal static class HaulingPointNet
	{
		private const float RequestCooldown = 1f;

		internal sealed class PendingState
		{
			private const float DebounceSeconds = 0.2f;
			private HaulingPointStatePacket pending;
			private float changedAt;

			public void Capture(HaulingPoint point, SettingsFields fields)
			{
				if (!MP.InSession || MP.Applying) return;
				fields &= SettingsFields.All;
				if (fields == SettingsFields.None) return;

				pending ??= new HaulingPointStatePacket();
				ReadFields(point, pending, fields);
				changedAt = Time.unscaledTime;
			}

			public void Flush(HaulingPoint point)
			{
				if (pending == null) return;
				if (!MP.InSession)
				{
					pending = null;
					return;
				}
				if (Time.unscaledTime - changedAt < DebounceSeconds) return;

				var packet = pending;
				pending = null;
				SendState(point, packet);
			}
		}

		/// <summary>The marker on a cell, or null when none is registered/live.</summary>
		internal static HaulingPoint Find(int cell)
		{
			var index = HaulingPointIndex.Current;
			return index != null && index.TryAt(cell, out var point) ? point : null;
		}

		public static string NameOf(HaulingPoint point)
		{
			var named = point != null ? point.GetComponent<UserNameable>() : null;
			return named != null ? (named.savedName ?? string.Empty) : string.Empty;
		}

		private static void ReadFields(HaulingPoint point, HaulingPointStatePacket packet, SettingsFields fields)
		{
			if ((fields & SettingsFields.SelfDestruct) != 0) packet.SelfDestruct = point.WillSelfDestruct;
			if ((fields & SettingsFields.Spill) != 0) packet.Spill = point.willSpill;
			if ((fields & SettingsFields.AllowBottle) != 0) packet.AllowBottle = point.allowManualPumpingStationFetching;
			packet.Fields |= fields;
		}

		private static void SendState(HaulingPoint point, HaulingPointStatePacket packet)
		{
			if (point == null || point.Removing) return;

			packet.Cell = Grid.PosToCell(point);
			if (Find(packet.Cell) != point) return;
			packet.Sender = MP.LocalId;

			try
			{
				if (MP.Role == SessionRole.Host) ApplyState(point, packet, SessionRole.Host);
				else PacketSenderAPI.SendToHost(packet, PacketSendMode.Reliable);
			}
			catch (Exception e) { Debug.LogWarning("[MoveThisHere/MP] SendState failed: " + e); }
		}

		public static void ApplyState(HaulingPointStatePacket packet)
		{
			var role = MP.Role;
			if (role == SessionRole.Solo || packet.Fields == SettingsFields.None ||
				(packet.Fields & ~SettingsFields.All) != 0) return;
			if (role == SessionRole.Client && packet.Fields != SettingsFields.All) return;

			var point = Find(packet.Cell);
			if (point == null) return;
			ApplyState(point, packet, role);
		}

		private static void ApplyState(HaulingPoint point, HaulingPointStatePacket packet, SessionRole role)
		{
			if (role == SessionRole.Host) ReadFields(point, packet, SettingsFields.All & ~packet.Fields);

			bool wasApplying = MP.Applying;
			MP.Applying = true;
			try
			{
				if (point.ApplyNetworkState(point.GetSliderValue(0), packet.SelfDestruct, packet.Spill, packet.AllowBottle))
					RefreshSideScreenIfOpen(point);
			}
			finally { MP.Applying = wasApplying; }

			if (role == SessionRole.Host)
			{
				ReadFields(point, packet, SettingsFields.All);
				PacketSenderAPI.SendToAllClients(packet, PacketSendMode.Reliable);
			}
		}

		internal static void RefreshSideScreenIfOpen(HaulingPoint point)
		{
			try
			{
				var selectable = point.GetComponent<KSelectable>();
				if (selectable == null || SelectTool.Instance == null) return;
				if (SelectTool.Instance.selected != selectable) return;

				SelectTool.Instance.Select(null, true);
				SelectTool.Instance.Select(selectable, true);
			}
			catch (Exception e) { Debug.LogWarning("[MoveThisHere/MP] side screen refresh failed: " + e); }
		}

		/// <summary>
		/// The native slider packet was applied to this marker (on a client by
		/// SliderControlHandler, on the host by the postfix after its own release or a
		/// client's proposal): refresh an open panel so the slider/input show the
		/// effective (clamped, rounded) value.
		/// </summary>
		public static void AfterNativeCapacityApplied(HaulingPoint point)
		{
			if (point != null) RefreshSideScreenIfOpen(point);
		}

		/// <summary>Client: ask the host what this marker holds right now.</summary>
		public static void RequestStorage(HaulingPoint point)
		{
			if (!MP.InSession || MP.Role != SessionRole.Client || point == null || point.Removing) return;

			var packet = new HaulingPointStoragePacket
			{
				Cell = Grid.PosToCell(point),
				Request = true,
				Sender = MP.LocalId,
			};

			try { PacketSenderAPI.SendToHost(packet, PacketSendMode.Reliable); }
			catch (Exception e) { Debug.LogWarning("[MoveThisHere/MP] RequestStorage failed: " + e); }
		}

		/// <summary>Host: broadcast the contents of one marker (the whole set, not one item).</summary>
		public static void SendStorage(HaulingPoint point)
		{
			if (!MP.InSession || MP.Role != SessionRole.Host || point == null || point.Removing) return;

			var packet = new HaulingPointStoragePacket
			{
				Cell = Grid.PosToCell(point),
				Request = false,
				Sender = MP.LocalId,
			};
			StorageContents.Capture(point, packet);

			try { PacketSenderAPI.SendToAllClients(packet, PacketSendMode.Reliable); }
			catch (Exception e) { Debug.LogWarning("[MoveThisHere/MP] SendStorage failed: " + e); }
		}

		public static void ApplyStorage(HaulingPointStoragePacket packet)
		{
			if (!MP.InSession) return;

			var point = Find(packet.Cell);
			if (point == null) return;

			if (packet.Request)
			{
				if (MP.Role == SessionRole.Host) SendStorage(point);
				return;
			}

			if (MP.Role == SessionRole.Host) return;

			var index = HaulingPointIndex.Current;
			StorageContents.Replace(point, packet.Items);
			if (index != null && index.IsLive(point)) index.ConfirmedStorage.Add(packet.Cell);
		}

		internal static void ResetAddress(HaulingPoint point)
		{
			var index = HaulingPointIndex.Current;
			if (index == null) return;
			int cell = Grid.PosToCell(point);
			index.LastRequestAt.Remove(cell);
			index.ConfirmedStorage.Remove(cell);
		}

		public static void RequestDespawn(HaulingPoint point)
		{
			if (!MP.InSession || point == null || point.Removing) return;

			int cell = Grid.PosToCell(point);
			float now = Time.unscaledTime;
			var requests = HaulingPointIndex.Current?.LastRequestAt;
			if (requests == null) return;
			PruneExpiredRequests(requests, now);
			if (requests.ContainsKey(cell)) return;
			requests[cell] = now;

			var packet = new HaulingPointDespawnPacket { Cell = cell, Sender = MP.LocalId, Request = true };
			try { PacketSenderAPI.SendToHost(packet, PacketSendMode.Reliable); }
			catch (Exception e) { Debug.LogWarning("[MoveThisHere/MP] RequestDespawn failed: " + e); }
		}

		private static void PruneExpiredRequests(Dictionary<int, float> requests, float now)
		{
			if (requests.Count == 0) return;
			var expired = new List<int>();
			foreach (var entry in requests)
			{
				if (now < entry.Value || now - entry.Value >= RequestCooldown) expired.Add(entry.Key);
			}
			foreach (int id in expired) requests.Remove(id);
		}

		public static void BroadcastDespawn(int cell) => BroadcastDespawn(cell, null);

		public static void BroadcastDespawn(int cell, List<HaulingPointStoragePacket.Item> dropped)
		{
			if (!MP.InSession) return;

			var packet = new HaulingPointDespawnPacket
			{
				Cell = cell,
				Sender = MP.LocalId,
				Request = false,
				Dropped = dropped ?? new List<HaulingPointStoragePacket.Item>(),
			};

			try { PacketSenderAPI.SendToAllClients(packet, PacketSendMode.Reliable); }
			catch (Exception e) { Debug.LogWarning("[MoveThisHere/MP] BroadcastDespawn failed: " + e); }
		}

		public static void ApplyDespawn(HaulingPointDespawnPacket packet)
		{
			if (!MP.InSession || !Grid.IsValidCell(packet.Cell)) return;

			if (packet.Request)
			{
				if (MP.Role != SessionRole.Host) return;

				var requested = Find(packet.Cell);
				if (requested == null)
				{
					BroadcastDespawn(packet.Cell);
					return;
				}

				var deconstructable = requested.GetComponent<DeconstructableHaulingPoint>();
				if (deconstructable != null) deconstructable.HostDeconstructAndBroadcast();
				return;
			}

			if (MP.Role != SessionRole.Client) return;
			var point = Find(packet.Cell);

			if (packet.Dropped != null && packet.Dropped.Count > 0 && ItemSync.ApplyDropped != null)
				ItemSync.ApplyDropped(packet.Cell, packet.Dropped, point);

			if (point == null) return;
			StorageContents.Discard(point);

			var remote = point.GetComponent<DeconstructableHaulingPoint>();
			if (remote != null) remote.RemoteDelete();
		}
	}
}

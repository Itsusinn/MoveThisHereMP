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
	///  * settings - the host commits edits and broadcasts the resulting state.
	///  * removal  - the host performs it (drop + delete) and tells the clients;
	///               a client only asks the host to do it, so item drops are
	///               spawned exactly once, on the host.
	/// </summary>
	internal static class HaulingPointNet
	{
		private const float RequestCooldown = 1f;

		internal struct PendingState
		{
			private const float DebounceSeconds = 0.2f;
			private HaulingPointStatePacket pending;
			private float changedAt;

			public void Capture(HaulingPoint point, SettingsFields fields)
			{
				if (!MP.InSession || MP.Applying) return;

				// A broadcast between two edits can overwrite the first value on
				// screen. Only another edit to that field may replace it here.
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

		public static string NameOf(HaulingPoint point)
		{
			var named = point.GetComponent<UserNameable>();
			return named != null ? (named.savedName ?? string.Empty) : string.Empty;
		}

		internal static HaulingPoint Find(int cell, string key) => Find(cell, key, out _, out _);

		private static HaulingPoint Find(int cell, string key, out bool cellHasPoint, out bool keyTaken)
		{
			cellHasPoint = false;
			keyTaken = false;
			if (!Grid.IsValidCell(cell)) return null;

			HaulingPoint match = null;
			key ??= string.Empty;
			foreach (var candidate in HaulingPointIndex.At(cell))
			{
				cellHasPoint = true;
				if (NameOf(candidate) != key) continue;
				if (keyTaken) return null;
				keyTaken = true;
				match = candidate;
			}
			return match;
		}

		private static void ReadFields(HaulingPoint point, HaulingPointStatePacket packet, SettingsFields fields)
		{
			if ((fields & SettingsFields.Capacity) != 0) packet.Capacity = point.GetSliderValue(0);
			if ((fields & SettingsFields.SelfDestruct) != 0) packet.SelfDestruct = point.WillSelfDestruct;
			if ((fields & SettingsFields.Spill) != 0) packet.Spill = point.willSpill;
			if ((fields & SettingsFields.AllowBottle) != 0) packet.AllowBottle = point.allowManualPumpingStationFetching;
			packet.Fields |= fields;
		}

		private static void SendState(HaulingPoint point, HaulingPointStatePacket packet)
		{
			if (point == null || point.Removing) return;

			packet.Cell = Grid.PosToCell(point);
			packet.Key = NameOf(point);
			if (Find(packet.Cell, packet.Key) != point) return;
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

			var point = Find(packet.Cell, packet.Key);
			if (point == null) return;
			ApplyState(point, packet, role);
		}

		private static void ApplyState(HaulingPoint point, HaulingPointStatePacket packet, SessionRole role)
		{
			// Fill in untouched fields from the host at commit time, including
			// when a debounced host edit follows a client proposal.
			if (role == SessionRole.Host) ReadFields(point, packet, SettingsFields.All & ~packet.Fields);

			bool wasApplying = MP.Applying;
			MP.Applying = true;
			try
			{
				// Even the author's panel can be showing an intervening broadcast.
				// Reselecting it can call the slider setter, so keep Applying set.
				if (point.ApplyNetworkState(packet.Capacity, packet.SelfDestruct, packet.Spill, packet.AllowBottle))
					RefreshSideScreenIfOpen(point);
			}
			finally { MP.Applying = wasApplying; }

			if (role == SessionRole.Host)
			{
				// Always confirm the effective values, including clamped capacity
				// and no-op proposals, to the author and every other client.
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

		public static void RequestRename(HaulingPoint point, string name)
		{
			var role = MP.Role;
			if (role == SessionRole.Solo || point.Removing) return;
			var packet = new HaulingPointRenamePacket
			{
				Cell = Grid.PosToCell(point),
				Key = NameOf(point),
				Name = name ?? string.Empty,
				Request = true
			};
			try
			{
				if (role == SessionRole.Client) PacketSenderAPI.SendToHost(packet, PacketSendMode.Reliable);
				else ApplyRename(packet);
			}
			catch (Exception e) { Debug.LogWarning("[MoveThisHere/MP] RequestRename failed: " + e); }
		}

		public static void ApplyRename(HaulingPointRenamePacket packet)
		{
			var role = MP.Role;
			if (role == SessionRole.Solo || packet.Request != (role == SessionRole.Host) || packet.Key == packet.Name) return;

			var point = Find(packet.Cell, packet.Key, out _, out _);
			if (point == null) return;
			Find(packet.Cell, packet.Name, out _, out bool nameTaken);
			if (nameTaken) return;
			var named = point.GetComponent<UserNameable>();
			if (named == null) return;

			HaulingPointRenamePatch.SetLocalName(named, packet.Name);
			ResetAddress(point);
			if (role == SessionRole.Host)
			{
				packet.Request = false;
				PacketSenderAPI.SendToAllClients(packet, PacketSendMode.Reliable);
			}
		}

		/// <summary>Client: ask the host what this marker holds right now.</summary>
		public static void RequestStorage(HaulingPoint point)
		{
			if (!MP.InSession || MP.Role != SessionRole.Client || point == null || point.Removing) return;

			var packet = new HaulingPointStoragePacket
			{
				Cell = Grid.PosToCell(point),
				Key = NameOf(point),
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
				Key = NameOf(point),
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

			var point = Find(packet.Cell, packet.Key, out _, out _);
			if (point == null) return;

			if (packet.Request)
			{
				// Only the host answers a contents request.
				if (MP.Role == SessionRole.Host) SendStorage(point);
				return;
			}

			// The host is the writer; a broadcast that loops back must not clear it.
			if (MP.Role == SessionRole.Host) return;

			var index = HaulingPointIndex.Current;
			StorageContents.Replace(point, packet.Items);
			if (index.IsLive(point)) index.ConfirmedStorage.Add((packet.Cell, NameOf(point)));
		}

		/// <summary>A spawn or rename can reuse a key before the next poll or cooldown expiry.</summary>
		internal static void ResetAddress(HaulingPoint point)
		{
			var address = (Grid.PosToCell(point), NameOf(point));
			var index = HaulingPointIndex.Current;
			if (index != null)
			{
				index.AddressVersion++;
				index.LastRequestAt.Remove(address);
				index.ConfirmedStorage.Remove(address);
			}
			point.Filters.ForgetConfirmation();
		}

		/// <summary>Host: announce a newly spawned marker to every client.</summary>
		public static void BroadcastSpawn(HaulingPoint point)
		{
			if (!MP.InSession || MP.Role != SessionRole.Host || point == null || point.Removing) return;

			var packet = new HaulingPointSpawnPacket
			{
				Cell = Grid.PosToCell(point),
				Key = NameOf(point),
				Capacity = point.GetSliderValue(0),
				SelfDestruct = point.WillSelfDestruct,
				Spill = point.willSpill,
				AllowBottle = point.allowManualPumpingStationFetching,
			};
			try { PacketSenderAPI.SendToAllClients(packet, PacketSendMode.Reliable); }
			catch (Exception e) { Debug.LogWarning("[MoveThisHere/MP] BroadcastSpawn failed: " + e); }
		}

		/// <summary>
		/// A client-created marker waits for the host's spawn packet; a copy
		/// created by ApplySpawn must not turn pending if its OnSpawn is deferred.
		/// </summary>
		internal static bool ShouldWaitForHostSpawn(bool loadedFromSave, bool networkSpawnConfirmed)
			=> MP.Role == SessionRole.Client && !loadedFromSave && !MP.Applying && !networkSpawnConfirmed;

		/// <summary>
		/// Client: create a marker announced by the host, or adopt the locally
		/// spawned pending copy if this peer was the author of the placement.
		/// </summary>
		public static void ApplySpawn(HaulingPointSpawnPacket packet)
		{
			if (!MP.InSession || MP.Role != SessionRole.Client || packet == null ||
				!Grid.IsValidCell(packet.Cell) || string.IsNullOrEmpty(packet.Key)) return;

			string key = packet.Key;
			bool wasApplying = MP.Applying;
			MP.Applying = true;
			try
			{
				var point = Find(packet.Cell, key);
				if (point == null)
				{
					foreach (var candidate in HaulingPointIndex.At(packet.Cell))
					{
						if (candidate == null || !candidate.PendingHostSpawn) continue;
						point = candidate;
						break;
					}
				}

				if (point == null)
				{
					var def = Assets.GetBuildingDef(HaulingPointConfig.Id);
					if (def == null) return;
					var built = def.Build(packet.Cell, Orientation.Neutral, null,
						new List<Tag> { TagManager.Create("Vacuum") }, 293.15f,
						"DEFAULT_FACADE", false, GameClock.Instance.GetTime());
					point = built != null ? built.GetComponent<HaulingPoint>() : null;
					if (point == null) return;
					// OnSpawn may run after this method resets MP.Applying.
					if (!point.isSpawned) point.NetworkSpawnConfirmed = true;
					HaulingPointIndex.Current?.Register(point);
				}

				point.PendingHostSpawn = false;
				var named = point.GetComponent<UserNameable>();
				if (named != null && NameOf(point) != key)
				{
					HaulingPointRenamePatch.SetLocalName(named, key);
					ResetAddress(point);
				}

				if (point.ApplyNetworkState(packet.Capacity, packet.SelfDestruct, packet.Spill, packet.AllowBottle))
					RefreshSideScreenIfOpen(point);
			}
			catch (Exception e)
			{
				Debug.LogWarning("[MoveThisHere/MP] ApplySpawn failed: " + e);
			}
			finally { MP.Applying = wasApplying; }
		}

		/// <summary>Client side: ask the host to remove it, do nothing locally yet.</summary>
		public static void RequestDespawn(HaulingPoint point)
		{
			if (!MP.InSession || point == null || point.Removing) return;

			int cell = Grid.PosToCell(point);
			string key = NameOf(point);
			float now = Time.unscaledTime;
			var requests = HaulingPointIndex.Current?.LastRequestAt;
			if (requests == null) return;
			PruneExpiredRequests(requests, now);
			if (requests.ContainsKey((cell, key))) return;
			requests[(cell, key)] = now;

			var packet = new HaulingPointDespawnPacket
			{
				Cell = cell,
				Key = key,
				Sender = MP.LocalId,
				Request = true
			};

			try { PacketSenderAPI.SendToHost(packet, PacketSendMode.Reliable); }
			catch (Exception e) { Debug.LogWarning("[MoveThisHere/MP] RequestDespawn failed: " + e); }
		}

		/// <summary>Forgets requests older than the cooldown so a retry is allowed and the table stays small.</summary>
		private static void PruneExpiredRequests(Dictionary<(int Cell, string Key), float> requests, float now)
		{
			if (requests.Count == 0) return;
			var expired = new List<(int Cell, string Key)>();
			foreach (var entry in requests)
			{
				// A clock that went backwards (new session, tests) must not lock a marker out.
				if (now < entry.Value || now - entry.Value >= RequestCooldown) expired.Add(entry.Key);
			}
			foreach (var id in expired) requests.Remove(id);
		}

		/// <summary>Host side: tell every client the building is gone.</summary>
		public static void BroadcastDespawn(int cell, string key)
			=> BroadcastDespawn(cell, key, null);

		/// <summary>Host side: removal plus the pickupables it left on the cell.</summary>
		public static void BroadcastDespawn(int cell, string key, List<HaulingPointStoragePacket.Item> dropped)
		{
			if (!MP.InSession) return;

			var packet = new HaulingPointDespawnPacket
			{
				Cell = cell,
				Key = key ?? string.Empty,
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
				// Only the host acts on a request.
				if (MP.Role != SessionRole.Host) return;

				var requested = Find(packet.Cell, packet.Key, out bool cellHasPoint, out _);
				if (requested == null)
				{
					// A renamed or ambiguously named point may still exist here.
					// Only confirm cleanup when the host's cell has no markers left.
					if (!cellHasPoint) BroadcastDespawn(packet.Cell, packet.Key);
					return;
				}

				var deconstructable = requested.GetComponent<DeconstructableHaulingPoint>();
				if (deconstructable != null) deconstructable.HostDeconstructAndBroadcast();
				return;
			}

			if (MP.Role != SessionRole.Client) return;
			var point = Find(packet.Cell, packet.Key, out _, out _);

			// The removal packet also carries what the host dropped. Adopt those
			// objects (or spawn the missing ones) before deleting the marker, so its
			// local contents copy is not the only thing the client ends up with.
			if (packet.Dropped != null && packet.Dropped.Count > 0 && ItemSync.ApplyDropped != null)
				ItemSync.ApplyDropped(packet.Cell, packet.Dropped, point);

			if (point == null) return;
			// Leftover client-side contents (for example an item the host merged
			// into another stack) must be destroyed, not released by Storage cleanup.
			StorageContents.Discard(point);

			var remote = point.GetComponent<DeconstructableHaulingPoint>();
			if (remote != null) remote.RemoteDelete();
		}
	}
}

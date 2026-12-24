using System;
using System.Collections.Generic;
using System.IO;
using ONI_Together.Networking.Packets.Architecture;
using UnityEngine;

namespace MoveThisHere.Multiplayer
{
	[Flags]
	public enum SettingsFields : byte
	{
		None = 0,
		SelfDestruct = 2,
		Spill = 4,
		AllowBottle = 8,
		All = SelfDestruct | Spill | AllowBottle
	}

	/// <summary>
	/// Building settings for one HaulingPoint. Since 2.6.0 it carries only the
	/// three user-menu toggles: capacity is synced by ONI Together's native
	/// ISingleSliderControl slider path, names by UserNameableChangePacket and
	/// filters by TreeFilterable/BuildingConfigPacket. ONI Together 0.9.1-alpha
	/// has no handler for these toggles, so the mod keeps this host-authoritative
	/// packet, addressed by cell (one hauling point per cell).
	/// </summary>
	public sealed class HaulingPointStatePacket : IPacket
	{
		public int Cell;
		public bool SelfDestruct;
		public bool Spill;
		public bool AllowBottle;
		/// <summary>Who authored the original edit.</summary>
		public ulong Sender;
		/// <summary>Edited fields in a proposal, All in a host confirmation.</summary>
		public SettingsFields Fields;

		public void Serialize(BinaryWriter writer)
		{
			writer.Write(Cell);
			writer.Write(SelfDestruct);
			writer.Write(Spill);
			writer.Write(AllowBottle);
			writer.Write(Sender);
			writer.Write((byte)Fields);
		}

		public void Deserialize(BinaryReader reader)
		{
			Cell = reader.ReadInt32();
			SelfDestruct = reader.ReadBoolean();
			Spill = reader.ReadBoolean();
			AllowBottle = reader.ReadBoolean();
			Sender = reader.ReadUInt64();
			Fields = (SettingsFields)reader.ReadByte();
		}

		public void OnDispatched()
		{
			try { HaulingPointNet.ApplyState(this); }
			catch (Exception e) { Debug.LogWarning("[MoveThisHere/MP] ApplyState failed: " + e); }
		}
	}

	/// <summary>
	/// Removal of a HaulingPoint. Deconstructing a hauling point calls
	/// DeleteObject() directly, bypassing the vanilla deconstruct pipeline, so
	/// ONI Together never sees it.
	///
	/// Request = true  : client asking the host to do it (host authority).
	/// Request = false : host telling everyone the building is gone.
	///
	/// Since 2.6.0 markers are unique per cell and tracked by ONI Together's
	/// building lifecycle (cell + MovePlacer layer), so the packet is addressed by
	/// cell only.
	/// </summary>
	public sealed class HaulingPointDespawnPacket : IPacket
	{
		public int Cell;
		public ulong Sender;
		public bool Request;
		/// <summary>
		/// The pickupables lying on the cell after the host dropped the marker's
		/// contents (empty for a request). Sent with the removal so the client can
		/// adopt the host's items by NetId instead of inventing local copies.
		/// </summary>
		public List<HaulingPointStoragePacket.Item> Dropped = new List<HaulingPointStoragePacket.Item>();

		public void Serialize(BinaryWriter writer)
		{
			writer.Write(Cell);
			writer.Write(Sender);
			writer.Write(Request);
			writer.Write(Dropped != null ? Dropped.Count : 0);
			if (Dropped != null)
				foreach (var item in Dropped) HaulingPointStoragePacket.WriteItem(writer, item);
		}

		public void Deserialize(BinaryReader reader)
		{
			Cell = reader.ReadInt32();
			Sender = reader.ReadUInt64();
			Request = reader.ReadBoolean();

			int count = reader.ReadInt32();
			Dropped = new List<HaulingPointStoragePacket.Item>(count < 0 ? 0 : count);
			for (int i = 0; i < count; i++) Dropped.Add(HaulingPointStoragePacket.ReadItem(reader));
		}

		public void OnDispatched()
		{
			try { HaulingPointNet.ApplyDespawn(this); }
			catch (Exception e) { Debug.LogWarning("[MoveThisHere/MP] ApplyDespawn failed: " + e); }
		}
	}

	/// <summary>
	/// Full stored contents of one hauling point, host-authoritative.
	///
	/// ONI Together's own StorageItemPacket is not enough: it describes one item by
	/// NetId and arrives before the item's spawn packet, so the receiver drops it
	/// (AGENTS.md §7.3). This packet carries what the marker holds, so the receiver can
	/// rebuild exactly that instead of guessing from delivery events. ONI Together
	/// 0.9.1-alpha does not install StorageSyncer on a hauling point, so the mod keeps
	/// this path; it is addressed by cell (one marker per cell).
	///
	/// Request = true : client asking the host for the current contents (sent when a
	///                  marker first appears on that client, and after a local store).
	/// Request = false: host telling every client the contents.
	/// </summary>
	public sealed class HaulingPointStoragePacket : IPacket
	{
		public struct Item
		{
			/// <summary>Prefab tag, e.g. "SandStone" or "Water".</summary>
			public string Prefab;
			public float Mass;
			public float Temperature;
			/// <summary>ONI Together NetId the host item is registered under; 0 if unknown.</summary>
			public int NetId;
		}

		public int Cell;
		public bool Request;
		public ulong Sender;
		public List<Item> Items = new List<Item>();

		public void Serialize(BinaryWriter writer)
		{
			writer.Write(Cell);
			writer.Write(Request);
			writer.Write(Sender);
			writer.Write(Items.Count);
			foreach (Item item in Items) WriteItem(writer, item);
		}

		public void Deserialize(BinaryReader reader)
		{
			Cell = reader.ReadInt32();
			Request = reader.ReadBoolean();
			Sender = reader.ReadUInt64();

			int count = reader.ReadInt32();
			Items = new List<Item>(count < 0 ? 0 : count);
			for (int i = 0; i < count; i++) Items.Add(ReadItem(reader));
		}

		internal static void WriteItem(BinaryWriter writer, Item item)
		{
			writer.Write(item.Prefab ?? string.Empty);
			writer.Write(item.Mass);
			writer.Write(item.Temperature);
			writer.Write(item.NetId);
		}

		internal static Item ReadItem(BinaryReader reader)
		{
			return new Item
			{
				Prefab = reader.ReadString(),
				Mass = reader.ReadSingle(),
				Temperature = reader.ReadSingle(),
				NetId = reader.ReadInt32(),
			};
		}

		public void OnDispatched()
		{
			try { HaulingPointNet.ApplyStorage(this); }
			catch (Exception e) { Debug.LogWarning("[MoveThisHere/MP] ApplyStorage failed: " + e); }
		}
	}
}

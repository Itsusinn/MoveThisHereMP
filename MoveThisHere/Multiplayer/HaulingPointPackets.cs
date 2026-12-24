using System;
using System.Collections.Generic;
using System.IO;
using ONI_Together.Networking.Packets.Architecture;
using UnityEngine;

namespace MoveThisHere.Multiplayer
{
	/// <summary>A null list asks for the saved filter. An empty list clears it.</summary>
	public sealed class HaulingPointFilterPacket : IPacket
	{
		public int Cell;
		public string Key = string.Empty;
		public bool Request;
		public List<string> Tags;

		public void Serialize(BinaryWriter writer)
		{
			writer.Write(Cell);
			writer.Write(Key ?? string.Empty);
			writer.Write(Request);
			writer.Write(Tags?.Count ?? -1);
			if (Tags != null)
				foreach (string tag in Tags) writer.Write(tag);
		}

		public void Deserialize(BinaryReader reader)
		{
			Cell = reader.ReadInt32();
			Key = reader.ReadString();
			Request = reader.ReadBoolean();
			int count = reader.ReadInt32();
			if (count < -1) throw new InvalidDataException("Invalid filter tag count");
			Tags = count == -1 ? null : new List<string>();
			for (int i = 0; i < count; i++) Tags.Add(reader.ReadString());
		}

		public void OnDispatched()
		{
			try { FilterSync.Apply(this); }
			catch (Exception e) { Debug.LogWarning("[MoveThisHere/MP] ApplyFilter failed: " + e); }
		}
	}

	public sealed class HaulingPointRenamePacket : IPacket
	{
		public int Cell;
		public string Key = string.Empty;
		public string Name = string.Empty;
		public bool Request;

		public void Serialize(BinaryWriter writer)
		{
			writer.Write(Cell);
			writer.Write(Key ?? string.Empty);
			writer.Write(Name ?? string.Empty);
			writer.Write(Request);
		}

		public void Deserialize(BinaryReader reader)
		{
			Cell = reader.ReadInt32();
			Key = reader.ReadString();
			Name = reader.ReadString();
			Request = reader.ReadBoolean();
		}

		public void OnDispatched()
		{
			try { HaulingPointNet.ApplyRename(this); }
			catch (Exception e) { Debug.LogWarning("[MoveThisHere/MP] ApplyRename failed: " + e); }
		}
	}

	[Flags]
	public enum SettingsFields : byte
	{
		None = 0,
		Capacity = 1,
		SelfDestruct = 2,
		Spill = 4,
		AllowBottle = 8,
		All = Capacity | SelfDestruct | Spill | AllowBottle
	}

	/// <summary>
	/// Building settings for one HaulingPoint (capacity slider + the three user
	/// menu toggles). ONI Together's generic side-screen sync sees the slider as an
	/// <c>ISingleSliderControl</c>, but not our user-menu toggles, and its slider hook
	/// duplicates every edit; <see cref="HaulingPointSliderPatch"/> therefore
	/// suppresses that path and this packet is the only writer for both.
	/// </summary>
	public sealed class HaulingPointStatePacket : IPacket
	{
		public int Cell;
		/// <summary>UserNameable name - several hauling points may share a cell.</summary>
		public string Key = string.Empty;
		public float Capacity;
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
			writer.Write(Key ?? string.Empty);
			writer.Write(Capacity);
			writer.Write(SelfDestruct);
			writer.Write(Spill);
			writer.Write(AllowBottle);
			writer.Write(Sender);
			writer.Write((byte)Fields);
		}

		public void Deserialize(BinaryReader reader)
		{
			Cell = reader.ReadInt32();
			Key = reader.ReadString();
			Capacity = reader.ReadSingle();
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
	/// Host broadcast that a new hauling point exists. ONI Together 0.9.1-alpha
	/// syncs buildings through OxySync building lifecycle keyed by cell + layer,
	/// which cannot distinguish stacked markers sharing MovePlacer; MoveThisHere
	/// keeps markers out of that lifecycle and broadcasts the host name and initial
	/// settings itself.
	/// </summary>
	public sealed class HaulingPointSpawnPacket : IPacket
	{
		public int Cell;
		public string Key = string.Empty;
		public float Capacity;
		public bool SelfDestruct;
		public bool Spill;
		public bool AllowBottle;

		public void Serialize(BinaryWriter writer)
		{
			writer.Write(Cell);
			writer.Write(Key ?? string.Empty);
			writer.Write(Capacity);
			writer.Write(SelfDestruct);
			writer.Write(Spill);
			writer.Write(AllowBottle);
		}

		public void Deserialize(BinaryReader reader)
		{
			Cell = reader.ReadInt32();
			Key = reader.ReadString();
			Capacity = reader.ReadSingle();
			SelfDestruct = reader.ReadBoolean();
			Spill = reader.ReadBoolean();
			AllowBottle = reader.ReadBoolean();
		}

		public void OnDispatched()
		{
			try { HaulingPointNet.ApplySpawn(this); }
			catch (Exception e) { Debug.LogWarning("[MoveThisHere/MP] ApplySpawn failed: " + e); }
		}
	}

	/// <summary>
	/// Removal of a HaulingPoint. Deconstructing a hauling point calls
	/// DeleteObject() directly, bypassing the vanilla deconstruct pipeline, so
	/// ONI Together never sees it.
	///
	/// Request = true  : client asking the host to do it (host authority).
	/// Request = false : host telling everyone the building is gone.
	/// </summary>
	public sealed class HaulingPointDespawnPacket : IPacket
	{
		public int Cell;
		public string Key = string.Empty;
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
			writer.Write(Key ?? string.Empty);
			writer.Write(Sender);
			writer.Write(Request);
			writer.Write(Dropped != null ? Dropped.Count : 0);
			if (Dropped != null)
				foreach (var item in Dropped) HaulingPointStoragePacket.WriteItem(writer, item);
		}

		public void Deserialize(BinaryReader reader)
		{
			Cell = reader.ReadInt32();
			Key = reader.ReadString();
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
	/// rebuild exactly that instead of guessing from delivery events.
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
		public string Key = string.Empty;
		public bool Request;
		public ulong Sender;
		public List<Item> Items = new List<Item>();

		public void Serialize(BinaryWriter writer)
		{
			writer.Write(Cell);
			writer.Write(Key ?? string.Empty);
			writer.Write(Request);
			writer.Write(Sender);
			writer.Write(Items.Count);
			foreach (Item item in Items) WriteItem(writer, item);
		}

		public void Deserialize(BinaryReader reader)
		{
			Cell = reader.ReadInt32();
			Key = reader.ReadString();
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

using System;
using System.IO;
using ONI_Together.Networking.Packets.Architecture;
using UnityEngine;

namespace MoveThisHere.Multiplayer
{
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

		public void Serialize(BinaryWriter writer)
		{
			writer.Write(Cell);
			writer.Write(Key ?? string.Empty);
			writer.Write(Capacity);
			writer.Write(SelfDestruct);
			writer.Write(Spill);
			writer.Write(AllowBottle);
			writer.Write(Sender);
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
	/// </summary>
	public sealed class HaulingPointDespawnPacket : IPacket
	{
		public int Cell;
		public string Key = string.Empty;
		public ulong Sender;
		public bool Request;

		public void Serialize(BinaryWriter writer)
		{
			writer.Write(Cell);
			writer.Write(Key ?? string.Empty);
			writer.Write(Sender);
			writer.Write(Request);
		}

		public void Deserialize(BinaryReader reader)
		{
			Cell = reader.ReadInt32();
			Key = reader.ReadString();
			Sender = reader.ReadUInt64();
			Request = reader.ReadBoolean();
		}

		public void OnDispatched()
		{
			try { HaulingPointNet.ApplyDespawn(this); }
			catch (Exception e) { Debug.LogWarning("[MoveThisHere/MP] ApplyDespawn failed: " + e); }
		}
	}
}

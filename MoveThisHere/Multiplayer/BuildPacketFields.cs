using System;
using System.Reflection;
using HarmonyLib;

namespace MoveThisHere.Multiplayer
{
	/// <summary>Resolve the shared 0.8.1/0.8.2 packet fields before installing either hook.</summary>
	internal sealed class BuildPacketFields
	{
		private const string TypeName = "ONI_Together.Networking.Packets.Tools.Build.BuildPacket";
		internal readonly Type PacketType;
		private readonly FieldInfo prefab, cell, orientation, layer;

		internal BuildPacketFields()
		{
			PacketType = AccessTools.TypeByName(TypeName) ?? throw new TypeLoadException(TypeName);
			prefab = Field<string>("PrefabID");
			cell = Field<int>("Cell");
			orientation = Field<Orientation>("Orientation");
			layer = Field<ObjectLayer>("ObjectLayer");
		}

		internal FieldInfo Field<T>(string name)
		{
			var field = PacketType.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
			if (field?.FieldType != typeof(T)) throw new MissingFieldException(TypeName, name);
			return field;
		}

		internal string Prefab(object packet) => (string)prefab.GetValue(packet);
		internal int Cell(object packet) => (int)cell.GetValue(packet);
		internal Orientation Orientation(object packet) => (Orientation)orientation.GetValue(packet);
		internal ObjectLayer Layer(object packet) => (ObjectLayer)layer.GetValue(packet);
	}
}

using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace MoveThisHere.Multiplayer
{
	/// <summary>
	/// ONI Together 0.8.2 calls TreeFilterableSync synchronously from the two
	/// tag postfixes. Keep the innermost call visible through those postfixes,
	/// including ordinary buildings nested inside a marker edit.
	/// </summary>
	internal static class HaulingPointFilterPatch
	{
		private const string PacketName = "ONI_Together.Networking.Packets.World.BuildingConfigPacket";
		private static Type packetType;
		private static FieldInfo netId, cell, hash, configType, value;
		private static object stringType;
		private static Func<MonoBehaviour, int> getNetId;
		private static bool installed;
		[ThreadStatic] private static Edit current;

		internal sealed class Edit
		{
			internal readonly Edit Previous = current;
			internal readonly TreeFilterable Filter;
			internal readonly int Hash;
			internal readonly string TagName;

			internal Edit(TreeFilterable filter, string operation, Tag tag)
			{
				Filter = filter;
				Hash = operation.GetHashCode();
				TagName = tag.Name;
			}
		}

		public static void Apply(Harmony harmony)
		{
			try
			{
				packetType = AccessTools.TypeByName(PacketName) ?? throw new TypeLoadException(PacketName);
				var assembly = packetType.Assembly;
				var packet = packetType.GetInterface("ONI_Together.Networking.Packets.Architecture.IPacket")
					?? throw new TypeLoadException("BuildingConfigPacket.IPacket");
				var sender = assembly.GetType("ONI_Together.Networking.PacketSender", true);
				var mode = packet.Assembly.GetType("ONI_Together.Networking.PacketSendMode", true);
				var kind = assembly.GetType("ONI_Together.Networking.Packets.World.BuildingConfigType", true);
				stringType = Enum.Parse(kind, "String");
				netId = Field("NetId", typeof(int));
				cell = Field("Cell", typeof(int));
				hash = Field("ConfigHash", typeof(int));
				configType = Field("ConfigType", kind);
				value = Field("StringValue", typeof(string));

				var extensions = assembly.GetType("ONI_Together.Networking.Extensions", true);
				var get = extensions.GetMethod("GetNetId", BindingFlags.Public | BindingFlags.Static | BindingFlags.ExactBinding,
					null, new[] { typeof(MonoBehaviour) }, null);
				if (get == null || get.IsGenericMethod || get.ReturnType != typeof(int))
					throw new MissingMethodException("Extensions", "GetNetId(MonoBehaviour)");
				getNetId = (Func<MonoBehaviour, int>)get.CreateDelegate(typeof(Func<MonoBehaviour, int>));

				var tree = typeof(TreeFilterable);
				var patch = typeof(HaulingPointFilterPatch);
				var guard = new HarmonyMethod(patch, nameof(BeforeSend));
				var finalizer = new HarmonyMethod(patch, nameof(Finalizer));
				harmony.Patch(Target(sender, "SendToHost", true, packet, mode), prefix: guard);
				harmony.Patch(Target(sender, "SendToAllClients", true, packet, mode), prefix: guard);
				harmony.Patch(Target(tree, "AddTagToFilter", false, typeof(Tag)),
					prefix: new HarmonyMethod(patch, nameof(BeforeAdd)), finalizer: finalizer);
				harmony.Patch(Target(tree, "RemoveTagFromFilter", false, typeof(Tag)),
					prefix: new HarmonyMethod(patch, nameof(BeforeRemove)), finalizer: finalizer);
				harmony.Patch(Target(tree, "UpdateFilters", false, typeof(HashSet<Tag>)),
					prefix: new HarmonyMethod(patch, nameof(BeforeUpdate)));
				harmony.Patch(Target(tree, "OnSpawn", false), postfix: new HarmonyMethod(patch, nameof(AfterSpawn)));
				installed = true;
				Debug.Log("[MoveThisHere/MP] TreeFilterable / PacketSender.SendToHost + SendToAllClients filter sync installed");
			}
			catch (Exception e)
			{
				Debug.LogWarning("[MoveThisHere/MP] could not install filter sync, leaving it to ONI Together: " + e);
			}
		}

		private static FieldInfo Field(string name, Type type)
		{
			var field = packetType.GetField(name, BindingFlags.Public | BindingFlags.Instance);
			return field?.FieldType == type ? field : throw new MissingFieldException(PacketName, name);
		}

		private static MethodInfo Target(Type type, string name, bool isStatic, params Type[] args)
		{
			var flags = BindingFlags.Public | BindingFlags.DeclaredOnly | BindingFlags.ExactBinding |
				(isStatic ? BindingFlags.Static : BindingFlags.Instance | BindingFlags.NonPublic);
			var method = type.GetMethod(name, flags, null, args, null);
			if (method == null || method.IsGenericMethod || method.ReturnType != typeof(void))
				throw new MissingMethodException(type.Name, name);
			return method;
		}

		public static void BeforeAdd(TreeFilterable __instance, Tag __0, out Edit __state)
			=> __state = Begin(__instance, "StorageFilterAdd", __0);

		public static void BeforeRemove(TreeFilterable __instance, Tag __0, out Edit __state)
			=> __state = Begin(__instance, "StorageFilterRemove", __0);

		private static Edit Begin(TreeFilterable tree, string operation, Tag tag)
		{
			if (!installed || !MP.InSession) return null;
			bool marker = tree.GetComponent<HaulingPoint>() != null;
			if (!marker && current == null) return null;
			return current = new Edit(marker ? tree : null, operation, tag);
		}

		public static void Finalizer(Edit __state)
		{
			if (__state != null && current == __state) current = __state.Previous;
		}

		public static bool BeforeSend(object __0)
		{
			var edit = current;
			if (edit?.Filter == null || __0?.GetType() != packetType) return true;
			try
			{
				return (int)hash.GetValue(__0) != edit.Hash || !stringType.Equals(configType.GetValue(__0))
					|| (string)value.GetValue(__0) != edit.TagName
					|| (int)cell.GetValue(__0) != Grid.PosToCell(edit.Filter)
					|| (int)netId.GetValue(__0) != getNetId(edit.Filter);
			}
			catch (Exception e)
			{
				Debug.LogWarning("[MoveThisHere/MP] filter check failed, sending upstream packet: " + e);
				return true;
			}
		}

		// OnSpawn itself can call UpdateFilters to reconcile saved tags and contents.
		public static void AfterSpawn(TreeFilterable __instance)
		{
			if (!installed) return;
			var point = __instance.GetComponent<HaulingPoint>();
			if (point != null) point.Filters.Tree = __instance;
		}

		// Add, remove and copy settings all end here. UI rebuilds can reapply the same set.
		public static void BeforeUpdate(TreeFilterable __instance, HashSet<Tag> __0)
		{
			if (!installed || MP.Applying || !MP.InSession) return;
			var point = __instance.GetComponent<HaulingPoint>();
			if (point != null && !point.Removing && point.Filters.Tree == __instance)
				point.Filters.BeforeUpdate(__0);
		}
	}
}

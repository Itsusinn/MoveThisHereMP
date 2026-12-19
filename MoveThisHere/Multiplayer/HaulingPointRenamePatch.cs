using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace MoveThisHere.Multiplayer
{
	/// <summary>
	/// ONI Together 0.8.2 sends UserNameableChangePacket synchronously from
	/// its SetName postfix, even when a prefix skipped the original. Keep
	/// the innermost call visible until all postfixes have finished.
	/// </summary>
	internal static class HaulingPointRenamePatch
	{
		private const string PacketName = "ONI_Together.Networking.Packets.World.Buildings.UserNameableChangePacket";
		private static Type packetType;
		private static FieldInfo netId, newName;
		private static Func<MonoBehaviour, int> getNetId;
		private static bool installed;
		[ThreadStatic] private static Rename current;

		internal sealed class Rename
		{
			internal readonly Rename Previous = current;
			internal readonly UserNameable Marker;
			internal readonly string Name;

			internal Rename(UserNameable marker, string name)
			{
				Marker = marker;
				Name = name;
			}
		}

		public static void Apply(Harmony harmony)
		{
			try
			{
				packetType = AccessTools.TypeByName(PacketName) ?? throw new TypeLoadException(PacketName);
				var send = UpstreamPacketSender.Resolve(packetType);
				const BindingFlags instance = BindingFlags.Public | BindingFlags.Instance | BindingFlags.ExactBinding;
				netId = packetType.GetField("NetId", instance);
				newName = packetType.GetField("NewName", instance);
				if (netId?.FieldType != typeof(int)) throw new MissingFieldException(PacketName, "NetId");
				if (newName?.FieldType != typeof(string)) throw new MissingFieldException(PacketName, "NewName");

				var extensions = packetType.Assembly.GetType("ONI_Together.Networking.Extensions");
				var get = extensions?.GetMethod("GetNetId", BindingFlags.Public | BindingFlags.Static | BindingFlags.ExactBinding,
					null, new[] { typeof(MonoBehaviour) }, null);
				if (get == null || get.IsGenericMethod || get.ReturnType != typeof(int))
					throw new MissingMethodException("Extensions", "GetNetId(MonoBehaviour)");
				getNetId = (Func<MonoBehaviour, int>)get.CreateDelegate(typeof(Func<MonoBehaviour, int>));

				var set = typeof(UserNameable).GetMethod(nameof(UserNameable.SetName), instance, null, new[] { typeof(string) }, null);
				if (set == null || set.IsGenericMethod || set.ReturnType != typeof(void))
					throw new MissingMethodException("UserNameable", "SetName(string)");

				var patch = typeof(HaulingPointRenamePatch);
				harmony.Patch(send, prefix: new HarmonyMethod(patch, nameof(BeforeSend)));
				harmony.Patch(set, prefix: new HarmonyMethod(patch, nameof(BeforeSetName)),
					finalizer: new HarmonyMethod(patch, nameof(Finalizer)));
				installed = true;
				Debug.Log("[MoveThisHere/MP] UserNameable.SetName / PacketSender.SendToAllOtherPeers rename filter installed");
			}
			catch (Exception e)
			{
				Debug.LogWarning("[MoveThisHere/MP] could not patch rename handling, leaving it to ONI Together: " + e);
			}
		}

		public static bool BeforeSetName(UserNameable __instance, string __0, out Rename __state)
		{
			__state = null;
			if (!installed || !MP.InSession) return true;
			var point = __instance.GetComponent<HaulingPoint>();
			// A nested ordinary building must mask its enclosing marker.
			current = __state = new Rename(point == null ? null : __instance, __0);
			if (point == null || MP.Applying || __instance.savedName == __0) return true;

			// UserNameable.OnSpawn can run first and supply the localized
			// title. Leave the empty name for HaulingPoint.OnSpawn to number.
			if (!point.isSpawned && string.IsNullOrEmpty(__instance.savedName)) return false;
			HaulingPointNet.RequestRename(point, __0);
			return false;
		}

		public static void Finalizer(Rename __state)
		{
			if (__state != null && current == __state) current = __state.Previous;
		}

		public static bool BeforeSend(object __0)
		{
			var rename = current;
			if (rename?.Marker == null || __0?.GetType() != packetType) return true;
			try
			{
				return (string)newName.GetValue(__0) != rename.Name || (int)netId.GetValue(__0) != getNetId(rename.Marker);
			}
			catch (Exception e)
			{
				Debug.LogWarning("[MoveThisHere/MP] rename filter failed, sending upstream packet: " + e);
				return true;
			}
		}

		internal static void SetLocalName(UserNameable named, string name)
		{
			bool wasApplying = MP.Applying;
			MP.Applying = true;
			try { named.SetName(name); }
			finally { MP.Applying = wasApplying; }
		}
	}
}

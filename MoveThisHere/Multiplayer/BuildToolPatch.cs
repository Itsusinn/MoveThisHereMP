using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace MoveThisHere.Multiplayer
{
	/// <summary>
	/// ONI Together 0.8.1/0.8.2 sends a BuildPacket synchronously in its TryBuild
	/// postfix, even when a repeated drag event returned without placing anything.
	/// Observe the tool and the sender, never another mod's Harmony patch method.
	/// </summary>
	internal static class BuildToolPatch
	{
		[ThreadStatic] private static Placement current;
		private static BuildPacketFields fields;
		private static FieldInfo instantBuild;

		internal sealed class Placement
		{
			internal readonly Placement Previous = current;
			internal readonly BuildingDef Def;
			internal readonly int Cell;
			internal readonly Orientation Orientation;
			private GameObject onLayer, onReplacementLayer;
			private bool placedBeforeNestedCall;
			internal bool Instantiated;

			internal Placement(BuildTool tool, int cell, BuildingDef def)
			{
				// Even a nested invalid call must mask the enclosing placement.
				if (tool == null || def == null || !Grid.IsValidCell(cell) || !ValidLayer(def.ObjectLayer)) return;
				Def = def;
				Cell = cell;
				Orientation = tool.GetBuildingOrientation;
				Snapshot();
			}

			private static bool ValidLayer(ObjectLayer layer) => (int)layer >= 0 && layer < ObjectLayer.NumLayers;

			// A nested TryBuild can write to the very same grid slot. Preserve
			// our evidence on entry and take a fresh baseline when it returns.
			internal void Pause() => placedBeforeNestedCall = Placed();

			internal void Snapshot()
			{
				if (Def == null) return;
				onLayer = Grid.Objects[Cell, (int)Def.ObjectLayer];
				if (ValidLayer(Def.ReplacementLayer))
					onReplacementLayer = Grid.Objects[Cell, (int)Def.ReplacementLayer];
			}

			internal bool Placed()
			{
				if (Def == null) return false;
				if (placedBeforeNestedCall) return true;
				var after = Grid.Objects[Cell, (int)Def.ObjectLayer];
				bool changed = after != null && after != onLayer;
				if (Def.PrefabID == HaulingPointConfig.Id)
					return changed && after.GetComponent<HaulingPoint>() != null;
				if (Instantiated || changed) return true;
				if (!ValidLayer(Def.ReplacementLayer)) return false;
				var replacement = Grid.Objects[Cell, (int)Def.ReplacementLayer];
				return replacement != null && replacement != onReplacementLayer;
			}
		}

		internal static void Apply(Harmony harmony, BuildPacketFields packetFields)
		{
			try
			{
				fields = packetFields;
				instantBuild = fields.Field<bool>("InstantBuild");
				if (instantBuild.IsInitOnly) throw new MissingFieldException("BuildPacket", "writable InstantBuild");

				// Shared.IPacket can be embedded in more than one assembly. Use the
				// interface implemented by the actual BuildPacket, not the API's copy.
				var packet = fields.PacketType.GetInterface("ONI_Together.Networking.Packets.Architecture.IPacket");
				var sender = fields.PacketType.Assembly.GetType("ONI_Together.Networking.PacketSender");
				var send = packet == null || sender == null ? null :
					sender.GetMethod("SendToAllOtherPeers", BindingFlags.Public | BindingFlags.Static,
						null, new[] { packet }, null);
				if (send == null || send.IsGenericMethod || send.ReturnType != typeof(void)
					|| send.GetParameters()[0].ParameterType != packet)
					throw new MissingMethodException("PacketSender", "SendToAllOtherPeers(IPacket)");

				const BindingFlags instance = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance
					| BindingFlags.DeclaredOnly | BindingFlags.ExactBinding;
				var tool = typeof(BuildTool).GetMethod("TryBuild", instance, null, new[] { typeof(int) }, null);
				if (tool == null || tool.IsGenericMethod || tool.ReturnType != typeof(void))
					throw new MissingMethodException("BuildTool", "TryBuild(int)");
				if (typeof(BuildTool).GetField("def", instance)?.FieldType != typeof(BuildingDef))
					throw new MissingFieldException("BuildTool", "def");

				var instantiate = typeof(BuildingDef).GetMethod("Instantiate", instance, null,
					new[] { typeof(Vector3), typeof(Orientation), typeof(IList<Tag>), typeof(int) }, null);
				if (instantiate == null || instantiate.IsGenericMethod || instantiate.ReturnType != typeof(GameObject))
					throw new MissingMethodException("BuildingDef", "Instantiate(Vector3, Orientation, IList<Tag>, int)");

				// Install tracking last so a partial installation stays inert.
				harmony.Patch(instantiate, postfix: new HarmonyMethod(typeof(BuildToolPatch), nameof(NoteInstantiated)));
				harmony.Patch(send, prefix: new HarmonyMethod(typeof(BuildToolPatch), nameof(BeforeSend)));
				harmony.Patch(tool, prefix: new HarmonyMethod(typeof(BuildToolPatch), nameof(Prefix)),
					finalizer: new HarmonyMethod(typeof(BuildToolPatch), nameof(Finalizer)));
				Debug.Log("[MoveThisHere/MP] BuildTool.TryBuild / PacketSender.SendToAllOtherPeers placement filter installed");
			}
			catch (Exception e)
			{
				Debug.LogWarning("[MoveThisHere/MP] could not filter outgoing placements, leaving sends to ONI Together: " + e);
			}
		}

		public static void Prefix(BuildTool __instance, int __0, BuildingDef ___def, out Placement __state)
		{
			__state = null;
			if (!MP.InSession) return;
			current?.Pause();
			current = __state = new Placement(__instance, __0, ___def);
		}

		public static void Finalizer(Placement __state)
		{
			if (__state == null || current != __state) return;
			current = __state.Previous;
			current?.Snapshot();
		}

		/// <summary>Queued blueprints can be sent before the grid slot is populated.</summary>
		public static void NoteInstantiated(BuildingDef __instance, Vector3 __0, GameObject __result)
		{
			if (current != null && current.Def == __instance && __result != null && current.Cell == Grid.PosToCell(__0))
				current.Instantiated = true;
		}

		public static bool BeforeSend(object __0)
		{
			var placement = current;
			if (placement == null || __0?.GetType() != fields.PacketType) return true;
			try
			{
				var def = placement.Def;
				if (def == null || fields.Cell(__0) != placement.Cell || fields.Prefab(__0) != def.PrefabID
					|| fields.Layer(__0) != def.ObjectLayer || fields.Orientation(__0) != placement.Orientation)
					return true;

				if (!placement.Placed()) return false;
				// Our receiver builds directly. Preserve the instant flag for an
				// upstream fallback without changing the game's debug mode.
				if (def.PrefabID == HaulingPointConfig.Id) instantBuild.SetValue(__0, true);
				return true;
			}
			catch (Exception e)
			{
				Debug.LogWarning("[MoveThisHere/MP] placement filter failed, sending upstream packet: " + e);
				return true;
			}
		}
	}
}

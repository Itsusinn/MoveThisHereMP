using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace MoveThisHere.Multiplayer
{
	/// <summary>
	/// ONI Together's placement validation rejects occupied cells. Build markers
	/// directly as the local Instantiate patch does, regardless of InstantBuild.
	/// </summary>
	internal static class BuildPacketPatch
	{
		private static BuildPacketFields fields;
		private static UpstreamBuildDedup duplicates;

		public static void Apply(Harmony harmony)
		{
			try
			{
				fields = new BuildPacketFields();
				// The send filter has its own fallback if only the sender changed.
				BuildToolPatch.Apply(harmony, fields);

				var target = fields.PacketType.GetMethod("OnDispatched", BindingFlags.Public | BindingFlags.Instance,
					null, Type.EmptyTypes, null);
				if (target == null || target.IsGenericMethod || target.ReturnType != typeof(void))
					throw new MissingMethodException("BuildPacket", "OnDispatched()");

				try
				{
					duplicates = new UpstreamBuildDedup(fields);
				}
				catch (MissingFieldException e)
				{
					Debug.LogWarning("[MoveThisHere/MP] leaving ordinary build orders to ONI Together: " + e);
				}

				harmony.Patch(target, prefix: new HarmonyMethod(typeof(BuildPacketPatch), nameof(Prefix)));
				Debug.Log("[MoveThisHere/MP] BuildPacket placement patch installed");
			}
			catch (Exception e)
			{
				Debug.LogWarning("[MoveThisHere/MP] could not patch BuildPacket.OnDispatched: " + e);
			}
		}

		public static bool Prefix(object __instance)
		{
			if (!MP.InSession || __instance?.GetType() != fields.PacketType) return true;
			try
			{
				string prefab = fields.Prefab(__instance);
				int cell = fields.Cell(__instance);
				if (!Grid.IsValidCell(cell)) return prefab != HaulingPointConfig.Id;

				var def = Assets.GetBuildingDef(prefab);
				if (def == null) return true;
				var orientation = fields.Orientation(__instance);
				if (prefab != HaulingPointConfig.Id)
					return duplicates == null || fields.Layer(__instance) != def.ObjectLayer
						|| !duplicates.IsRepeat(__instance, def, cell, orientation);

				if (Grid.Solid[cell] || MovePlacerConflict.HasMoveOrder(cell)) return false;
				var elements = new List<Tag> { TagManager.Create("Vacuum") };
				def.Build(cell, orientation, null, elements, 293.15f, "DEFAULT_FACADE",
					playsound: false, GameClock.Instance.GetTime());
				return false;
			}
			catch (Exception e)
			{
				Debug.LogWarning("[MoveThisHere/MP] build dispatch failed, applying upstream packet: " + e);
				return true;
			}
		}
	}
}

using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace MoveThisHere.Multiplayer
{
	/// <summary>
	/// Receive-side compatibility for peers sending repeated drag orders. Keep
	/// this separate from marker placement, where stacking is intentional.
	/// </summary>
	internal sealed class UpstreamBuildDedup
	{
		private readonly FieldInfo materials;
		private int frame = -1;
		private readonly HashSet<(int Cell, string Prefab, ObjectLayer Layer, Orientation Orientation, string Material)>
			orders = new HashSet<(int, string, ObjectLayer, Orientation, string)>();

		internal UpstreamBuildDedup(BuildPacketFields fields)
		{
			materials = fields.Field<List<string>>("MaterialTags");
		}

		internal bool IsRepeat(object packet, BuildingDef def, int cell, Orientation orientation)
		{
			var tags = (List<string>)materials.GetValue(packet);
			string material = tags?.Count > 0 ? tags[0] : null;

			if (Time.frameCount != frame)
			{
				frame = Time.frameCount;
				orders.Clear();
			}

			if (Occupied(def, cell, def.ObjectLayer, material)) return true;
			if (def.ReplacementLayer != ObjectLayer.NumLayers &&
				Occupied(def, cell, def.ReplacementLayer, material)) return true;

			// A queued blueprint may not be on the grid until the next frame.
			return !orders.Add((cell, def.PrefabID, def.ObjectLayer, orientation, material));
		}

		private static bool Occupied(BuildingDef def, int cell, ObjectLayer layer, string material)
		{
			if ((int)layer < 0 || layer >= ObjectLayer.NumLayers) return false;
			var obj = Grid.Objects[cell, (int)layer];
			if (obj == null || obj.GetComponent<Building>()?.Def != def) return false;
			if (obj.GetComponent<Constructable>() != null) return true;
			if (obj.GetComponent<BuildingComplete>() == null) return false;

			// BuildPacket.HandleReplacement{Queued,Instant} allows the same tile
			// def with a different material. Leave that decision to the game.
			if (layer != def.ObjectLayer || !def.Replaceable || def.ReplacementLayer == ObjectLayer.NumLayers)
				return true;
			var primary = obj.GetComponent<PrimaryElement>();
			return material != null && primary != null && primary.Element != null &&
				primary.Element.tag == TagManager.Create(material);
		}
	}
}

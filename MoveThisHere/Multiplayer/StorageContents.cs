using System.Collections.Generic;
using UnityEngine;

namespace MoveThisHere.Multiplayer
{
	/// <summary>
	/// Converts a marker's Storage to and from the item list in
	/// <see cref="HaulingPointStoragePacket"/>.
	///
	/// Kept out of <see cref="HaulingPointNet"/> so the multiplayer tests (which
	/// link that file) do not need real Unity objects; the game side is exercised
	/// in-game.
	/// </summary>
	internal static class StorageContents
	{
		internal static void Capture(HaulingPoint point, HaulingPointStoragePacket packet)
		{
			var storage = point.GetComponent<Storage>();
			if (storage == null || storage.items == null) return;

			foreach (var item in storage.items)
			{
				if (item == null) continue;
				var primary = item.GetComponent<PrimaryElement>();
				if (primary == null) continue;

				packet.Items.Add(new HaulingPointStoragePacket.Item
				{
					Prefab = item.PrefabID().ToString(),
					Mass = primary.Mass,
					Temperature = primary.Temperature,
				});
			}
		}

		/// <summary>
		/// Rebuild the marker's storage from the host's list. Existing items are removed
		/// without dropping them in the world; the respawned copies keep the deterministic
		/// item NetId ONI Together's registry already knows.
		/// </summary>
		internal static void Replace(HaulingPoint point, List<HaulingPointStoragePacket.Item> items)
		{
			var storage = point.GetComponent<Storage>();
			if (storage == null) return;

			bool wasApplying = MP.Applying;
			MP.Applying = true;
			try
			{
				if (storage.items != null)
				{
					for (int i = storage.items.Count - 1; i >= 0; i--)
					{
						var existing = storage.items[i];
						if (existing == null) continue;
						storage.Remove(existing, false);
						if (existing != null) Util.KDestroyGameObject(existing);
					}
				}

				Vector3 position = Grid.CellToPosCCC(Grid.PosToCell(point), Grid.SceneLayer.Ore);
				foreach (var item in items)
				{
					var spawned = Spawn(item, position);
					if (spawned != null) storage.Store(spawned, true, false, false, false);
				}
			}
			finally { MP.Applying = wasApplying; }
		}

		private static GameObject Spawn(HaulingPointStoragePacket.Item item, Vector3 position)
		{
			float mass = Mathf.Max(0.001f, item.Mass);
			float temperature = item.Temperature > 0f ? item.Temperature : 293.15f;
			string prefabId = item.Prefab ?? string.Empty;

			var element = ElementLoader.FindElementByName(prefabId);
			if (element != null && element.substance != null)
				return element.substance.SpawnResource(position, mass, temperature, 0, 0, true, false, false);

			var template = Assets.GetPrefab(TagManager.Create(prefabId));
			if (template == null) return null;

			var go = Util.KInstantiate(template, position);
			if (go == null) return null;
			var primary = go.GetComponent<PrimaryElement>();
			if (primary != null)
			{
				primary.Mass = mass;
				primary.Temperature = temperature;
			}
			go.SetActive(true);
			return go;
		}
	}
}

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
					NetId = ItemSync.NetIds != null ? ItemSync.NetIds.Get(item) : 0,
				});
			}
		}

		/// <summary>
		/// Rebuild the marker's storage from the host's list, reusing the object the
		/// client already has under each host NetId. That object may be a stale ground
		/// copy left where the item was picked up; adopting it removes the copy instead
		/// of adding a second, differently-numbered stack next to it.
		/// </summary>
		internal static void Replace(HaulingPoint point, List<HaulingPointStoragePacket.Item> items)
		{
			var storage = point.GetComponent<Storage>();
			if (storage == null) return;

			bool wasApplying = MP.Applying;
			MP.Applying = true;
			try
			{
				if (ItemSync.NetIds == null)
				{
					ReplaceLocally(storage, items, point);
					return;
				}

				// Contents the host no longer lists (including a stale local copy) go away.
				var keep = new HashSet<int>();
				foreach (var item in items)
					if (item.NetId != 0) keep.Add(item.NetId);

				if (storage.items != null)
				{
					for (int i = storage.items.Count - 1; i >= 0; i--)
					{
						var existing = storage.items[i];
						if (existing == null) continue;
						int id = ItemSync.NetIds.Get(existing);
						if (id != 0 && keep.Contains(id)) continue;
						storage.Remove(existing, false);
						if (existing != null) Util.KDestroyGameObject(existing);
					}
				}

				Vector3 position = Grid.CellToPosCCC(Grid.PosToCell(point), Grid.SceneLayer.Ore);
				foreach (var item in items)
				{
					GameObject go = item.NetId != 0 ? ItemSync.NetIds.Find(item.NetId) : null;
					if (go != null)
					{
						var pickupable = go.GetComponent<Pickupable>();
						var owner = pickupable != null ? pickupable.storage : null;
						if (owner == storage)
						{
							Apply(item, go);
							continue;
						}

						// A ground ghost or another container: take the object over rather
						// than spawning a second one with the same NetId.
						if (owner != null) owner.Remove(go, false);
					}
					else
					{
						go = Spawn(item, position);
						if (go == null) continue;
						if (item.NetId != 0) ItemSync.NetIds.Set(go, item.NetId);
					}

					Apply(item, go);
					if (!storage.items.Contains(go)) storage.Store(go, true, false, false, false);
				}
			}
			finally { MP.Applying = wasApplying; }
		}

		/// <summary>
		/// Client removal: drop the marker's local copy of the contents without
		/// releasing it to the ground. The host's removal packet already applied the
		/// real dropped items; anything still in this storage (a merged-away NetId or
		/// liquid the host spilled) would otherwise become a duplicate on deletion.
		/// </summary>
		internal static void Discard(HaulingPoint point)
		{
			var storage = point.GetComponent<Storage>();
			if (storage == null) return;

			bool wasApplying = MP.Applying;
			MP.Applying = true;
			try
			{
				if (storage.items == null) return;
				for (int i = storage.items.Count - 1; i >= 0; i--)
				{
					var existing = storage.items[i];
					if (existing == null) continue;
					storage.Remove(existing, false);
					if (existing != null) Util.KDestroyGameObject(existing);
				}
			}
			finally { MP.Applying = wasApplying; }
		}

		/// <summary>Old behaviour for peers without ONI Together: rebuild from scratch.</summary>
		private static void ReplaceLocally(Storage storage, List<HaulingPointStoragePacket.Item> items, HaulingPoint point)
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

		private static void Apply(HaulingPointStoragePacket.Item item, GameObject go)
		{
			var primary = go.GetComponent<PrimaryElement>();
			if (primary == null) return;
			primary.Mass = Mathf.Max(0.001f, item.Mass);
			if (item.Temperature > 0f) primary.Temperature = item.Temperature;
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

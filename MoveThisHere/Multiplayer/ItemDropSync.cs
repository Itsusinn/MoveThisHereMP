using System;
using System.Collections.Generic;
using UnityEngine;

namespace MoveThisHere.Multiplayer
{
	/// <summary>
	/// The game-side half of dropped-item sync. ONI Together never announces a
	/// pickupable that was already spawned before it was stored, so the host's
	/// Storage.DropAll leaves clients with whatever copy they built from the
	/// contents packet. These helpers read the host's real world items after the
	/// drop and put the same objects (same NetId) on the client.
	/// </summary>
	internal static class ItemDropSync
	{
		internal static List<HaulingPointStoragePacket.Item> CaptureCellItems(int cell)
		{
			var items = new List<HaulingPointStoragePacket.Item>();
			if (!Grid.IsValidCell(cell)) return items;

			var head = Grid.Objects[cell, (int)ObjectLayer.Pickupables];
			var pickupable = head != null ? head.GetComponent<Pickupable>() : null;
			var node = pickupable != null ? pickupable.objectLayerListItem : null;
			while (node != null)
			{
				var go = node.gameObject;
				if (go != null)
				{
					var primary = go.GetComponent<PrimaryElement>();
					items.Add(new HaulingPointStoragePacket.Item
					{
						Prefab = go.PrefabID().ToString(),
						Mass = primary != null ? primary.Mass : 0f,
						Temperature = primary != null ? primary.Temperature : 293.15f,
						NetId = ItemSync.NetIds != null ? ItemSync.NetIds.Get(go) : 0,
					});
				}
				node = node.nextItem;
			}
			return items;
		}

		internal static void ApplyDroppedItems(int cell, List<HaulingPointStoragePacket.Item> items, HaulingPoint point)
		{
			if (items == null || items.Count == 0) return;
			if (ItemSync.NetIds == null || !Grid.IsValidCell(cell)) return;

			bool wasApplying = MP.Applying;
			MP.Applying = true;
			try
			{
				foreach (var item in items) EnsureAt(cell, item);
			}
			catch (Exception e)
			{
				Debug.LogWarning("[MoveThisHere/MP] apply dropped items failed: " + e);
			}
			finally { MP.Applying = wasApplying; }
		}

		/// <summary>
		/// Keep only what the drop changed: new items and stacks its merge grew.
		/// Unrelated items already lying on the cell are not the host's to re-send.
		/// </summary>
		internal static List<HaulingPointStoragePacket.Item> Diff(
			List<HaulingPointStoragePacket.Item> before,
			List<HaulingPointStoragePacket.Item> after)
		{
			var result = new List<HaulingPointStoragePacket.Item>();
			if (after == null) return result;

			var oldMass = new Dictionary<int, float>();
			if (before != null)
			{
				foreach (var item in before)
					if (item.NetId != 0) oldMass[item.NetId] = item.Mass;
			}

			foreach (var item in after)
			{
				if (item.NetId != 0 && oldMass.TryGetValue(item.NetId, out float mass)
					&& Math.Abs(mass - item.Mass) < 0.001f)
					continue;
				result.Add(item);
			}
			return result;
		}

		/// <summary>Adopt the host's object if this peer has it, otherwise recreate it under the host's NetId.</summary>
		private static void EnsureAt(int cell, HaulingPointStoragePacket.Item item)
		{
			// Without a host NetId there is no object to adopt and no identity to
			// register; spawning one here would just add a duplicate.
			if (item.NetId == 0) return;

			var go = ItemSync.NetIds.Find(item.NetId);
			if (go != null)
			{
				var pickupable = go.GetComponent<Pickupable>();
				var owner = pickupable != null ? pickupable.storage : null;
				if (owner != null) owner.Remove(go, false);

				// Storage.MakeWorldActive is private; repeat its steps. OnStore(null)
				// is what updates Pickupable.storage and the pickupable layer.
				go.transform.SetParent(null);
				go.transform.position = Grid.CellToPosCCC(cell, Grid.SceneLayer.Ore);
				go.SetActive(true);
				Apply(go, item);
				go.Trigger((int)GameHashes.OnStore, null);
				return;
			}

			Vector3 position = Grid.CellToPosCCC(cell, Grid.SceneLayer.Ore);
			GameObject spawned = null;

			var element = ElementLoader.FindElementByName(item.Prefab);
			if (element != null && element.substance != null)
			{
				spawned = element.substance.SpawnResource(position, item.Mass, item.Temperature, 0, 0, true, false, false);
			}
			else
			{
				var prefab = Assets.GetPrefab(TagManager.Create(item.Prefab));
				if (prefab != null)
				{
					spawned = Util.KInstantiate(prefab, position);
					if (spawned != null)
					{
						Apply(spawned, item);
						spawned.SetActive(true);
					}
				}
			}

			if (spawned == null) return;
			ItemSync.NetIds.Set(spawned, item.NetId);
		}

		private static void Apply(GameObject go, HaulingPointStoragePacket.Item item)
		{
			var primary = go.GetComponent<PrimaryElement>();
			if (primary == null) return;
			primary.Mass = Mathf.Max(0.001f, item.Mass);
			if (item.Temperature > 0f) primary.Temperature = item.Temperature;
		}
	}
}

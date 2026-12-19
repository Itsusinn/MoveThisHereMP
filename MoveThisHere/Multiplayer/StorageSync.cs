using System;
using System.Collections.Generic;
using UnityEngine;

namespace MoveThisHere.Multiplayer
{
	/// <summary>
	/// Client-side catch-up for markers that existed before this client joined: the
	/// world transfer rebuilds the buildings but not their storage, so each client
	/// asks the host once per marker and the host answers with
	/// <see cref="HaulingPointStoragePacket"/>. Filters use the same poll with
	/// independent confirmations. The ticker is created only when ONI
	/// Together is present and does nothing outside a client session.
	/// </summary>
	internal static class StorageSync
	{
		private const float PollSeconds = 2f;

		private static bool initialized;

		internal static void Init()
		{
			if (initialized) return;
			initialized = true;

			try
			{
				var host = new GameObject("MoveThisHere_StorageSync");
				UnityEngine.Object.DontDestroyOnLoad(host);
				host.AddComponent<StorageSyncBehaviour>();
			}
			catch (Exception e)
			{
				Debug.LogWarning("[MoveThisHere/MP] storage sync ticker failed: " + e);
			}
		}

		internal static void Tick()
		{
			var index = HaulingPointIndex.Current;
			if (index == null) return;
			if (MP.Role != SessionRole.Client)
			{
				// A new session starts with whatever this client has; old answers do not apply.
				index.ConfirmedStorage.Clear();
				index.FilterSession = null;
				return;
			}
			if (Time.unscaledTime < index.NextPoll) return;
			index.NextPoll = Time.unscaledTime + PollSeconds;

			// Resolve uniqueness once for the batch, even for a large stack.
			var points = index.Snapshot();
			var present = new HashSet<(int Cell, string Key)>();
			var ambiguous = new HashSet<(int Cell, string Key)>();
			foreach (var point in points)
			{
				if (!index.IsLive(point)) continue;
				var key = (Grid.PosToCell(point), HaulingPointNet.NameOf(point));
				if (!present.Add(key)) ambiguous.Add(key);
			}
			index.ConfirmedStorage.IntersectWith(present);

			int version = index.AddressVersion;
			foreach (var point in points)
			{
				if (index != HaulingPointIndex.Current) return;
				if (!index.IsLive(point)) continue;
				var key = (Grid.PosToCell(point), HaulingPointNet.NameOf(point));
				// A synchronous callback may have changed the stack since the snapshot.
				bool resolved = version == index.AddressVersion;
				if (!resolved || !ambiguous.Contains(key)) point.Filters.Poll(point, resolved);
				if (index == HaulingPointIndex.Current && index.IsLive(point) && !index.ConfirmedStorage.Contains(key))
					HaulingPointNet.RequestStorage(point);
			}
		}
	}

	/// <summary>Main-thread pump for <see cref="StorageSync"/>.</summary>
	internal sealed class StorageSyncBehaviour : MonoBehaviour
	{
		private void Update() => StorageSync.Tick();
	}
}

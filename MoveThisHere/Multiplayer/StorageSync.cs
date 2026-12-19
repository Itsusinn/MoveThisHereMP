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
		private static float nextPoll;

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
			if (!MP.InSession || MP.Role != SessionRole.Client || Game.Instance == null)
			{
				// A new session starts with whatever this client has; old answers do not apply.
				HaulingPointNet.ClearConfirmedStorage();
				FilterSync.EndClientSession();
				return;
			}
			if (Time.unscaledTime < nextPoll) return;
			nextPoll = Time.unscaledTime + PollSeconds;

			var present = new HashSet<(int Cell, string Key)>();
			foreach (var point in UnityEngine.Object.FindObjectsOfType<HaulingPoint>())
			{
				if (point == null || point.Removing) continue;
				var key = (Grid.PosToCell(point), HaulingPointNet.NameOf(point));
				present.Add(key);
				point.Filters.Poll(point);
				if (HaulingPointNet.IsStorageConfirmed(key.Item1, key.Item2)) continue;

				// Unconfirmed marker: ask once per poll until the host answers.
				HaulingPointNet.RequestStorage(point);
			}

			HaulingPointNet.PruneConfirmedStorage(present);
		}
	}

	/// <summary>Main-thread pump for <see cref="StorageSync"/>.</summary>
	internal sealed class StorageSyncBehaviour : MonoBehaviour
	{
		private void Update() => StorageSync.Tick();
	}
}

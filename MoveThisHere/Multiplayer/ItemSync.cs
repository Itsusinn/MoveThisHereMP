using System;
using System.Collections.Generic;
using UnityEngine;

namespace MoveThisHere.Multiplayer
{
	/// <summary>
	/// The game-side pieces of item identity and drops, kept behind hooks so
	/// <see cref="StorageContents"/> and <see cref="HaulingPointNet"/> stay
	/// runnable in the multiplayer tests (no Unity scene, no ONI Together).
	///
	/// <see cref="NetworkIdentitySync"/> fills these in when ONI Together is
	/// present; until then every item has NetId 0 and the old contents path runs.
	/// </summary>
	internal interface IItemNetIds
	{
		/// <summary>The ONI Together NetId of an item, or 0 when it has none.</summary>
		int Get(GameObject go);

		/// <summary>Registers an item under the host's NetId (adopting the id).</summary>
		bool Set(GameObject go, int netId);

		/// <summary>The live object registered under a NetId, or null.</summary>
		GameObject Find(int netId);
	}

	internal static class ItemSync
	{
		internal static IItemNetIds NetIds;

		/// <summary>Host: pickupables lying on a cell after the drop.</summary>
		internal static Func<int, List<HaulingPointStoragePacket.Item>> CaptureCell = null;

		/// <summary>Client: make the host's dropped items exist at a cell.</summary>
		internal static Action<int, List<HaulingPointStoragePacket.Item>, HaulingPoint> ApplyDropped;
	}
}

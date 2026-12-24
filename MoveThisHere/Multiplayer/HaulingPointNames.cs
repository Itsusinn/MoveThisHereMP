using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace MoveThisHere.Multiplayer
{
	/// <summary>
	/// Name assignment for hauling points (one per cell since 2.6.0).
	///
	/// Renames themselves go through ONI Together's native UserNameable sync.
	/// This helper only numbers a freshly spawned marker and rejects a duplicate
	/// that an old save or a stale drag could put on an occupied cell.
	/// </summary>
	internal static class HaulingPointNames
	{
		/// <summary>
		/// Called from HaulingPoint.OnSpawn. Returns false when the marker is a
		/// duplicate on an occupied cell and must be rejected (OnSpawn destroys it).
		/// </summary>
		internal static bool AssignOnSpawn(HaulingPoint point, string localizedTitle, bool loadedFromSave)
		{
			int cell = Grid.PosToCell(point);
			var index = HaulingPointIndex.Current;
			if (index != null && !index.RegisterIfFree(point))
				return false;

			var named = point.GetComponent<UserNameable>();
			if (named == null) return true;

			bool solo = MP.Role == SessionRole.Solo;
			if (string.IsNullOrEmpty(named.savedName) ||
				(!loadedFromSave && named.savedName == localizedTitle))
			{
				// The duplicate cleared the cell, so the name pool is empty here.
				string name = solo ? SoloName(localizedTitle, Empty) : SessionName(Empty);
				SetLocalName(named, name);
			}

			return true;
		}

		private static readonly HashSet<string> Empty = new(StringComparer.Ordinal);

		private static void SetLocalName(UserNameable named, string name)
		{
			bool wasApplying = MP.Applying;
			MP.Applying = true;
			try { named.SetName(name); }
			finally { MP.Applying = wasApplying; }
		}

		// The prefab ID is invariant. Treat every existing name as opaque,
		// even when a player chose something that looks like a numbered name.
		private static string SessionName(HashSet<string> names)
		{
			for (int i = 1; ; i++)
			{
				string name = HaulingPointConfig.Id + " #" + i.ToString(CultureInfo.InvariantCulture);
				if (!names.Contains(name)) return name;
			}
		}

		// Single player keeps the original localized numbering (max + 1) that the
		// original mod saved into `savedName` on every spawn.
		private static string SoloName(string title, HashSet<string> names)
		{
			int maxIndex = 0;
			foreach (string name in names)
			{
				if (string.IsNullOrEmpty(name) || !name.StartsWith(title)) continue;
				string suffix = name.Substring(title.Length).Trim();
				if (suffix.StartsWith("#")) suffix = suffix.Substring(1).Trim();
				if (int.TryParse(suffix, out int index) && index > maxIndex) maxIndex = index;
			}
			return $"{title} #{maxIndex + 1}";
		}
	}
}

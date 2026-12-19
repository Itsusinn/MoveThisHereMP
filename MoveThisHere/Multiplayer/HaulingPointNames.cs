using System;
using System.Collections.Generic;
using System.Globalization;

namespace MoveThisHere.Multiplayer
{
	internal static class HaulingPointNames
	{
		internal static void AssignOnSpawn(HaulingPoint point, string localizedTitle, bool loadedFromSave)
		{
			var named = point.GetComponent<UserNameable>();
			if (named == null) return;

			bool solo = MP.Role == SessionRole.Solo;
			if (string.IsNullOrEmpty(named.savedName) ||
				(solo && !loadedFromSave && named.savedName == localizedTitle))
			{
				int cell = Grid.PosToCell(point);
				var names = new HashSet<string>(StringComparer.Ordinal);
				foreach (var other in UnityEngine.Object.FindObjectsOfType<HaulingPoint>())
				{
					if (other == null || other == point || other.Removing || Grid.PosToCell(other) != cell) continue;
					names.Add(HaulingPointNet.NameOf(other));
				}

				string name = solo ? SoloName(localizedTitle, names) : SessionName(names);
				HaulingPointRenamePatch.SetLocalName(named, name);
			}

			if (!solo) HaulingPointNet.ResetAddress(point);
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

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace MoveThisHere.Multiplayer
{
	/// <summary>
	/// One index per loaded game, including before hosting. KMonoBehaviour.OnDestroy
	/// skips OnCleanUp on scene changes, so never keep a static list of markers.
	///
	/// Since 2.6.0 a cell holds at most one hauling point, so the index also owns
	/// the single-cell rule: a marker is registered only when it is the live entry
	/// of its cell, and late deserialization or spawn of a duplicate is refused.
	/// </summary>
	internal sealed class HaulingPointIndex
	{
		private static readonly ConditionalWeakTable<Game, HaulingPointIndex> games = new();
		internal static HaulingPointIndex Current =>
			Game.Instance == null ? null : games.GetOrCreateValue(Game.Instance);

		// Unity's destroyed objects compare equal to null. Late cleanup must
		// remove only this managed instance, even if its cell was reused.
		private sealed class Identity : IEqualityComparer<HaulingPoint>
		{
			public bool Equals(HaulingPoint x, HaulingPoint y) => ReferenceEquals(x, y);
			public int GetHashCode(HaulingPoint point) => RuntimeHelpers.GetHashCode(point);
		}

		private readonly Dictionary<int, HaulingPoint> cells = new();
		private readonly Dictionary<HaulingPoint, int> registered = new(new Identity());

		// Contents address belongs to the same game as the markers. A new game can
		// reuse the very same cells without an intervening tick.
		internal readonly Dictionary<int, float> LastRequestAt = new();
		internal readonly HashSet<int> ConfirmedStorage = new();
		internal float NextPoll;

		/// <summary>True when the cell currently has a registered live marker.</summary>
		internal bool TryAt(int cell, out HaulingPoint point)
		{
			point = null;
			if (!cells.TryGetValue(cell, out var candidate)) return false;
			if (!IsLive(candidate))
			{
				Unregister(candidate);
				return false;
			}
			point = candidate;
			return true;
		}

		/// <summary>
		/// Registers the marker if its cell is free. Returns false when another
		/// live marker holds the cell; the caller must reject the duplicate.
		/// Idempotent for the same instance and cell.
		/// </summary>
		internal bool RegisterIfFree(HaulingPoint point)
		{
			if (point == null) return false;
			int cell = Grid.PosToCell(point);
			if (!Grid.IsValidCell(cell)) return false;

			if (registered.TryGetValue(point, out int previous))
			{
				if (previous == cell && cells.TryGetValue(cell, out var occupant) && ReferenceEquals(occupant, point))
					return true;
				Unregister(point);
			}

			if (cells.TryGetValue(cell, out var existing))
			{
				if (!IsLive(existing)) Unregister(existing);
				else return false;
			}

			cells.Add(cell, point);
			registered.Add(point, cell);
			return true;
		}

		internal void Unregister(HaulingPoint point)
		{
			if (point == null || !registered.TryGetValue(point, out int cell)) return;
			registered.Remove(point);
			if (cells.TryGetValue(cell, out var occupant) && ReferenceEquals(occupant, point))
				cells.Remove(cell);
		}

		internal bool IsLive(HaulingPoint point)
		{
			if (point == null || point.Removing)
			{
				Unregister(point);
				return false;
			}
			return registered.ContainsKey(point) && point.gameObject.activeInHierarchy;
		}

		internal List<HaulingPoint> Snapshot()
		{
			var result = new List<HaulingPoint>(registered.Count);
			foreach (var point in registered.Keys)
				if (IsLive(point)) result.Add(point);
			return result;
		}
	}
}

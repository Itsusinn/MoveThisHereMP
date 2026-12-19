using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace MoveThisHere.Multiplayer
{
	/// <summary>
	/// One index per loaded game, including before hosting. KMonoBehaviour.OnDestroy
	/// skips OnCleanUp on scene changes, so never keep a static list of markers.
	/// </summary>
	internal sealed class HaulingPointIndex
	{
		private static readonly ConditionalWeakTable<Game, HaulingPointIndex> games = new();
		internal static HaulingPointIndex Current =>
			Game.Instance == null ? null : games.GetOrCreateValue(Game.Instance);

		// Unity's destroyed objects compare equal to null. Late cleanup must
		// remove only this managed instance, even if its address was reused.
		private sealed class Identity : IEqualityComparer<HaulingPoint>
		{
			public bool Equals(HaulingPoint x, HaulingPoint y) => ReferenceEquals(x, y);
			public int GetHashCode(HaulingPoint point) => RuntimeHelpers.GetHashCode(point);
		}

		private readonly Dictionary<int, LinkedList<HaulingPoint>> cells = new();
		// Remember the node so cleaning up a whole stack is linear, even when
		// Grid.PosToCell can no longer be called on the destroyed objects.
		private readonly Dictionary<HaulingPoint, (int Cell, LinkedListNode<HaulingPoint> Node)> registered =
			new(new Identity());

		// Address state belongs to the same game as the markers. A new game
		// can reuse the very same cells and names without an intervening tick.
		internal readonly Dictionary<(int Cell, string Key), float> LastRequestAt = new();
		internal readonly HashSet<(int Cell, string Key)> ConfirmedStorage = new();
		internal object FilterSession;
		internal float NextPoll;
		internal int AddressVersion;

		internal void Register(HaulingPoint point)
		{
			if (point == null || point.Removing) return;
			int cell = Grid.PosToCell(point);
			if (registered.TryGetValue(point, out var previous))
			{
				if (previous.Cell == cell) return;
				Unregister(point);
			}
			if (!Grid.IsValidCell(cell)) return;
			if (!cells.TryGetValue(cell, out var points))
				cells.Add(cell, points = new LinkedList<HaulingPoint>());
			registered.Add(point, (cell, points.AddLast(point)));
			AddressVersion++;
		}

		internal void Unregister(HaulingPoint point)
		{
			if (!registered.TryGetValue(point, out var entry)) return;
			registered.Remove(point);
			var points = cells[entry.Cell];
			points.Remove(entry.Node);
			if (points.Count == 0) cells.Remove(entry.Cell);
			AddressVersion++;
		}

		// Callers only read names here. Finish iterating before invoking game callbacks.
		internal static IEnumerable<HaulingPoint> At(int cell)
		{
			var index = Current;
			if (index == null || !index.cells.TryGetValue(cell, out var points)) yield break;
			var node = points.First;
			while (node != null)
			{
				var point = node.Value;
				node = node.Next;
				if (index.IsLive(point)) yield return point;
			}
		}

		// A send may spawn or clean up another marker. Recheck membership
		// before using each entry, and let additions wait until the next poll.
		internal List<HaulingPoint> Snapshot() => new(registered.Keys);

		internal bool IsLive(HaulingPoint point)
		{
			if (point == null || point.Removing)
			{
				Unregister(point);
				return false;
			}
			return registered.ContainsKey(point) && point.gameObject.activeInHierarchy;
		}
	}
}

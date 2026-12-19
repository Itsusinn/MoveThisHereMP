using System;
using System.Collections.Generic;
using ONI_Together.Networking;
using ONI_Together_API.Networking;
using UnityEngine;

namespace MoveThisHere.Multiplayer
{
	/// <summary>Transient state only. TreeFilterable owns the accepted set and its save data.</summary>
	internal struct FilterSync
	{
		// A new token invalidates all confirmations without retaining old Unity objects.
		private object confirmedSession;
		internal TreeFilterable Tree;
		private HashSet<Tag> beforeEdit;

		internal void ForgetConfirmation() => confirmedSession = null;

		// Share the contents ticker, but retry independently if one answer arrives early.
		internal void Poll(HaulingPoint point, bool resolved = false)
		{
			if (Tree == null || point.Removing) return;
			var index = HaulingPointIndex.Current;
			if (index == null) return;
			index.FilterSession ??= new object();
			if (confirmedSession != index.FilterSession && MP.Role == SessionRole.Client)
				Send(point, SessionRole.Client, query: true, resolved: resolved);
		}

		// A category click can update hundreds of leaves synchronously.
		internal void BeforeUpdate(HashSet<Tag> next)
		{
			if (Tree == null || beforeEdit != null) return;
			var current = Tree.GetTags();
			if (!current.SetEquals(next)) beforeEdit = new HashSet<Tag>(current);
		}

		internal void Flush(HaulingPoint point)
		{
			if (beforeEdit == null) return;
			var previous = beforeEdit;
			beforeEdit = null;
			if (point.Removing || Tree == null || previous.SetEquals(Tree.GetTags())) return;
			var role = MP.Role;
			if (role != SessionRole.Solo) Send(point, role, query: false);
		}

		private static void Send(HaulingPoint point, SessionRole role, bool query, bool resolved = false)
		{
			var packet = new HaulingPointFilterPacket
			{
				Cell = Grid.PosToCell(point),
				Key = HaulingPointNet.NameOf(point),
				Request = role == SessionRole.Client
			};
			if (!resolved && HaulingPointNet.Find(packet.Cell, packet.Key) != point) return;
			if (!query)
			{
				packet.Tags = new List<string>();
				foreach (var tag in point.Filters.Tree.GetTags()) packet.Tags.Add(tag.Name);
				packet.Tags.Sort(StringComparer.Ordinal);
			}
			try
			{
				if (packet.Request) PacketSenderAPI.SendToHost(packet, PacketSendMode.Reliable);
				else PacketSenderAPI.SendToAllClients(packet, PacketSendMode.Reliable);
			}
			catch (Exception e) { Debug.LogWarning("[MoveThisHere/MP] SendFilter failed: " + e); }
		}

		internal static void Apply(HaulingPointFilterPacket packet)
		{
			var role = MP.Role;
			if (role == SessionRole.Solo || packet.Request != (role == SessionRole.Host)) return;
			var point = HaulingPointNet.Find(packet.Cell, packet.Key);
			if (point == null || point.Filters.Tree == null) return;

			if (packet.Tags != null)
			{
				var index = HaulingPointIndex.Current;
				var tags = new HashSet<Tag>();
				foreach (string name in packet.Tags)
				{
					if (string.IsNullOrEmpty(name)) return;
					tags.Add(new Tag(name));
				}
				// An earlier broadcast must not erase an unsent client click.
				if (role == SessionRole.Client) point.Filters.Flush(point);
				var filter = point.Filters.Tree;
				if (!filter.GetTags().SetEquals(tags))
				{
					bool wasApplying = MP.Applying;
					MP.Applying = true;
					try
					{
						filter.UpdateFilters(tags);
						HaulingPointNet.RefreshSideScreenIfOpen(point);
					}
					finally { MP.Applying = wasApplying; }
				}
				if (role == SessionRole.Client)
					point.Filters.confirmedSession = index.FilterSession ??= new object();
			}

			if (role == SessionRole.Host)
			{
				// Always acknowledge with the effective set, even for a no-op proposal.
				point.Filters.beforeEdit = null;
				Send(point, role, query: false, resolved: true);
			}
		}
	}
}

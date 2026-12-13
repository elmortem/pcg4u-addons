using System;
using System.Collections.Generic;
using System.Threading;
using Unity.Mathematics;

namespace PCG.Splines
{
	internal static class RouteReachability
	{
		public static int Search(List<RouteInspection> routes, RouteProfile profile, string address, CancellationToken ct)
		{
			if (profile.Required == 0)
			{
				return 0;
			}
			var vertices = new Dictionary<int, List<double3>>();
			var outgoing = new Dictionary<int, List<int>>();
			var exits = new HashSet<int>();
			foreach (var edge in routes)
			{
				ct.ThrowIfCancellationRequested();
				Register(edge, edge.Start, edge.Arcs[0].A);
				Register(edge, edge.End, edge.Arcs[edge.Arcs.Length - 1].D);
				if (edge.Exit)
				{
					exits.Add(edge.End);
				}
				if (edge.Clear)
				{
					if (!outgoing.TryGetValue(edge.Start, out var targets))
					{
						targets = new List<int>();
						outgoing.Add(edge.Start, targets);
					}
					targets.Add(edge.End);
				}
			}

			var visited = new HashSet<int> { profile.Origin };
			var queue = new Queue<int>();
			queue.Enqueue(profile.Origin);
			while (queue.Count > 0)
			{
				ct.ThrowIfCancellationRequested();
				if (!outgoing.TryGetValue(queue.Dequeue(), out var targets))
				{
					continue;
				}
				foreach (int target in targets)
				{
					ct.ThrowIfCancellationRequested();
					if (visited.Add(target))
					{
						queue.Enqueue(target);
					}
				}
			}

			foreach (var edge in routes)
			{
				ct.ThrowIfCancellationRequested();
				edge.FromOrigin = visited.Contains(edge.Start);
				edge.Reached = visited.Contains(edge.End);
				edge.DeadEnd = !exits.Contains(edge.End) && !outgoing.ContainsKey(edge.End);
			}
			exits.IntersectWith(visited);
			return exits.Count;

			void Register(RouteInspection edge, int id, double3 position)
			{
				if (!vertices.TryGetValue(id, out var points))
				{
					points = new List<double3>();
					vertices.Add(id, points);
				}
				foreach (var previous in points)
				{
					ct.ThrowIfCancellationRequested();
					if (previous.Equals(position))
					{
						return;
					}
					if (math.distance(previous, position) > profile.JoinTolerance)
					{
						throw new ArgumentException($"{address} Routes element {edge.Element}, row {edge.Row}. Endpoints of vertex {id} are farther apart than Join Tolerance.");
					}
				}
				points.Add(position);
			}
		}
	}
}

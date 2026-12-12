using System;
using System.Collections.Generic;
using System.Threading;
using PCG.Polygons;
using Unity.Mathematics;

namespace PCG.Grammar
{
	public sealed class GrammarSkeleton
	{
		private readonly List<GrammarSkeletonPatch> _patches = new();
		private readonly List<GrammarSkeletonArc> _arcs = new();
		private readonly CancellationToken _token;
		private readonly double _epsilon;
		private readonly List<GrammarWaveEdge> _front = new();
		private readonly List<List<GrammarWaveEdge>> _rings = new();
		private double _time;
		private double _area;
		private double _swept;

		public IReadOnlyList<GrammarSkeletonPatch> Patches => _patches;
		public IReadOnlyList<GrammarSkeletonArc> Arcs => _arcs;
		public double Peak => _time;
		public double FootprintArea => _area;
		public double ProjectedArea => _swept;

		public GrammarSkeleton(Polygon2D polygon, GrammarRoofMode mode = GrammarRoofMode.Hip,
			string gableAttribute = "gable", CancellationToken ct = default)
		{
			_token = ct;
			ct.ThrowIfCancellationRequested();
			if (polygon.Outer == null || polygon.Outer.Length < 3)
			{
				throw new ArgumentException("A closed footprint needs three distinct vertices.");
			}
			polygon.GetBounds(out var min, out var max);
			_epsilon = Math.Max(1e-8, math.length((double2)max - min) * 1e-9);
			if (mode == GrammarRoofMode.GableEdges &&
				(!polygon.HasEdgeData() || polygon.EdgeAttributes.GetColumn<bool>(gableAttribute) == null))
			{
				throw new ArgumentException($"Supply a bool edge attribute named '{gableAttribute}'.");
			}
			AddRing(polygon, polygon.Outer, 0, false, mode, gableAttribute);
			for (int i = 0; i < polygon.Holes.Count; i++)
			{
				AddRing(polygon, polygon.Holes[i], polygon.HoleEdgeOffset(i), true, mode, gableAttribute);
			}
			if (mode == GrammarRoofMode.GableRectangle)
			{
				MarkRectangle();
			}
			Validate();
			Sweep();
		}

		private void AddRing(Polygon2D polygon, float2[] points, int offset, bool hole, GrammarRoofMode mode, string attribute)
		{
			var ring = new List<GrammarWaveEdge>();
			double area = 0;
			for (int i = 0; i < points.Length; i++)
			{
				_token.ThrowIfCancellationRequested();
				double2 a = points[i];
				double2 b = points[(i + 1) % points.Length];
				if (!math.all(math.isfinite(a)))
				{
					throw new ArgumentException("All footprint coordinates must be finite.");
				}
				area += Cross(a - (double2)points[0], b - (double2)points[0]) * 0.5;
			}
			if (Math.Abs(area) <= _epsilon * _epsilon)
			{
				throw new ArgumentException("The footprint contains a ring with no area.");
			}
			_area += (hole ? -1 : 1) * Math.Abs(area);
			bool reverse = area < 0 != hole;
			for (int i = 0; i < points.Length; i++)
			{
				int index = reverse ? points.Length - 1 - i : i;
				double2 a = points[index];
				double2 b = points[(index + 1) % points.Length];
				if (math.distance(a, b) <= _epsilon)
				{
					continue;
				}
				bool fixedEdge = mode == GrammarRoofMode.GableEdges && polygon.GetEdge<bool>(attribute, offset + index);
				ring.Add(new GrammarWaveEdge(reverse ? b : a, reverse ? a : b, offset + index, fixedEdge ? 0 : 1));
			}
			MergeCollinear(ring);
			_rings.Add(ring);
			_front.AddRange(ring);
		}

		private static void MergeCollinear(List<GrammarWaveEdge> ring)
		{
			for (int i = ring.Count - 1; i >= 0 && ring.Count > 2; i--)
			{
				var edge = ring[i];
				var previous = ring[(i + ring.Count - 1) % ring.Count];
				if (Math.Abs(Cross(previous.Direction, edge.Direction)) > 1e-9)
				{
					continue;
				}
				if (math.dot(previous.Direction, edge.Direction) < 0 || previous.Speed != edge.Speed)
				{
					throw new ArgumentException("A contour doubles back or changes speed on a straight edge.");
				}
				previous.B = edge.B;
				ring.RemoveAt(i);
			}
			if (ring.Count < 3)
			{
				throw new ArgumentException("A contour collapsed to fewer than three edges.");
			}
		}

		private void MarkRectangle()
		{
			if (_rings.Count != 1 || _front.Count != 4)
			{
				throw new ArgumentException("Gable Rectangle requires a four-sided rectangle without holes.");
			}
			for (int i = 0; i < 4; i++)
			{
				if (Math.Abs(math.dot(_front[i].Direction, _front[(i + 1) % 4].Direction)) > 1e-5)
				{
					throw new ArgumentException("Gable Rectangle requires right angles.");
				}
			}
			int shortEdge = math.lengthsq(_front[0].B - _front[0].A) < math.lengthsq(_front[1].B - _front[1].A) ? 0 : 1;
			_front[shortEdge].Speed = 0;
			_front[shortEdge + 2].Speed = 0;
		}

		private void Validate()
		{
			var adjacent = new Dictionary<GrammarWaveEdge, GrammarWaveEdge>();
			foreach (var ring in _rings)
			{
				for (int i = 0; i < ring.Count; i++)
				{
					var next = ring[(i + 1) % ring.Count];
					if (ring[i].Speed == 0 && next.Speed == 0)
					{
						throw new ArgumentException("Fixed gable edges must not meet each other.");
					}
					adjacent.Add(ring[i], next);
				}
			}
			for (int i = 0; i < _front.Count; i++)
			{
				_token.ThrowIfCancellationRequested();
				var e = _front[i];
				for (int j = i + 1; j < _front.Count; j++)
				{
					var f = _front[j];
					if (adjacent[e] == f || adjacent[f] == e)
					{
						continue;
					}
					if (Crosses(e, f.A, f.B) && Crosses(f, e.A, e.B)
						&& math.all(math.min(e.A, e.B) <= math.max(f.A, f.B) + _epsilon)
						&& math.all(math.min(f.A, f.B) <= math.max(e.A, e.B) + _epsilon))
					{
						throw new ArgumentException("Footprint edges must not intersect or touch.");
					}
				}
				if (e.Speed != 0)
				{
					_arcs.Add(new GrammarSkeletonArc(Lift(e.A, 0), Lift(e.B, 0), GrammarArcRole.Eave, e.Index));
				}
			}
			for (int i = 1; i < _rings.Count; i++)
			{
				for (int j = 0; j < _rings.Count; j++)
				{
					if (i != j && Contains(_rings[j], _rings[i][0].A) != (j == 0))
					{
						throw new ArgumentException("Each hole must be inside the outer ring and outside all other holes.");
					}
				}
			}
		}

		private bool Crosses(GrammarWaveEdge edge, double2 a, double2 b)
		{
			double da = math.dot(edge.Normal, a - edge.A);
			double db = math.dot(edge.Normal, b - edge.A);
			return Math.Min(da, db) <= _epsilon && Math.Max(da, db) >= -_epsilon;
		}

		private static bool Contains(List<GrammarWaveEdge> ring, double2 p)
		{
			bool inside = false;
			foreach (var e in ring)
			{
				if (e.A.y > p.y != e.B.y > p.y && p.x < e.A.x + (p.y - e.A.y) * (e.B.x - e.A.x) / (e.B.y - e.A.y))
				{
					inside = !inside;
				}
			}
			return inside;
		}

		private void Sweep()
		{
			int budget = _front.Count * 3 + 1;
			while (_front.Count > 0)
			{
				_token.ThrowIfCancellationRequested();
				if (--budget < 0)
				{
					throw new InvalidOperationException("The wavefront did not converge. Check for nearly coincident edges.");
				}
				foreach (var ring in _rings)
				{
					for (int i = 0; i < ring.Count; i++)
					{
						var a = ring[(i + ring.Count - 1) % ring.Count];
						var b = ring[i];
						double det = Cross(a.Normal, b.Normal);
						if (Math.Abs(det) < 1e-10)
						{
							throw new ArgumentException("Parallel wavefront edges cannot define a corner.");
						}
						a.EndVelocity = b.StartVelocity = new double2(
							a.Speed * b.Normal.y - b.Speed * a.Normal.y,
							b.Speed * a.Normal.x - a.Speed * b.Normal.x) / det;
					}
				}
				double delta = NextEvent();
				if (!double.IsFinite(delta))
				{
					throw new ArgumentException("The moving edges do not close. Check the gable edge selection.");
				}
				Advance(delta);
				Reconnect();
			}
			if (Math.Abs(_swept - _area) > Math.Max(1e-7, _area * 1e-6))
			{
				throw new InvalidOperationException("The skeleton does not cover the complete footprint.");
			}
		}

		private double NextEvent()
		{
			double next = double.PositiveInfinity;
			foreach (var vertex in _front)
			{
				_token.ThrowIfCancellationRequested();
				double shrink = math.dot(vertex.StartVelocity - vertex.EndVelocity, vertex.Direction);
				if (shrink > 1e-10)
				{
					next = Math.Min(next, math.length(vertex.B - vertex.A) / shrink);
				}
				foreach (var edge in _front)
				{
					double closing = edge.Speed - math.dot(vertex.StartVelocity, edge.Normal);
					if (closing <= 1e-10)
					{
						continue;
					}
					double distance = math.dot(vertex.A - edge.A, edge.Normal);
					if (distance <= _epsilon)
					{
						continue;
					}
					double delta = distance / closing;
					if (delta >= next)
					{
						continue;
					}
					var hit = vertex.A + vertex.StartVelocity * delta;
					var start = edge.A + edge.StartVelocity * delta;
					var end = edge.B + edge.EndVelocity * delta;
					if (math.dot(hit - start, edge.Direction) >= -_epsilon && math.dot(end - hit, edge.Direction) >= -_epsilon)
					{
						next = delta;
					}
				}
			}
			return next;
		}

		private void Advance(double delta)
		{
			double endTime = _time + delta;
			foreach (var ring in _rings)
			{
				for (int i = 0; i < ring.Count; i++)
				{
					var edge = ring[i];
					var previous = ring[(i + ring.Count - 1) % ring.Count];
					var a = edge.A + edge.StartVelocity * delta;
					var b = edge.B + edge.EndVelocity * delta;
					var start = Lift(edge.A, _time);
					var end = Lift(a, endTime);
					_swept += edge.Speed * delta * (math.distance(edge.A, edge.B) + math.distance(a, b)) * 0.5;
					_patches.Add(new GrammarSkeletonPatch(start, Lift(edge.B, _time), Lift(b, endTime), end, edge.Index, edge.Speed == 0));
					var role = previous.Speed == 0 || edge.Speed == 0 ? GrammarArcRole.Gable :
						Cross(previous.Direction, edge.Direction) > 0 ? GrammarArcRole.Hip : GrammarArcRole.Valley;
					_arcs.Add(previous.Speed == 0
						? new GrammarSkeletonArc(end, start, role, previous.Index)
						: new GrammarSkeletonArc(start, end, role, edge.Index));
					edge.A = a;
					edge.B = b;
				}
			}
			_time = endTime;
		}

		private void Reconnect()
		{
			var vertices = new List<double2>();
			foreach (var edge in _front)
			{
				_token.ThrowIfCancellationRequested();
				if (!vertices.Exists(p => math.distance(p, edge.A) <= _epsilon))
				{
					vertices.Add(edge.A);
				}
			}
			var pieces = new Dictionary<(int Start, int End), GrammarWaveEdge>();
			var order = new List<(int Start, int End)>();
			var cuts = new List<(double Along, int Id)>();
			foreach (var edge in _front)
			{
				_token.ThrowIfCancellationRequested();
				double length = math.distance(edge.A, edge.B);
				if (length <= _epsilon)
				{
					continue;
				}
				cuts.Clear();
				for (int j = 0; j < vertices.Count; j++)
				{
					var delta = vertices[j] - edge.A;
					double along = math.dot(delta, edge.Direction);
					if (along >= -_epsilon && along <= length + _epsilon && Math.Abs(math.dot(delta, edge.Normal)) <= _epsilon)
					{
						cuts.Add((along, j));
					}
				}
				cuts.Sort();
				for (int j = 1; j < cuts.Count; j++)
				{
					int a = cuts[j - 1].Id;
					int b = cuts[j].Id;
					if (pieces.Remove((b, a)))
					{
						_arcs.Add(new GrammarSkeletonArc(Lift(vertices[a], _time), Lift(vertices[b], _time), GrammarArcRole.Ridge, edge.Index));
					}
					else
					{
						var piece = new GrammarWaveEdge(vertices[a], vertices[b], edge.Index, edge.Speed);
						if (!pieces.TryAdd((a, b), piece))
						{
							throw new ArgumentException("Two wavefront segments overlap in the same direction.");
						}
						order.Add((a, b));
					}
				}
			}
			_front.Clear();
			_rings.Clear();
			var visited = new HashSet<(int, int)>();
			foreach (var first in order)
			{
				if (!pieces.ContainsKey(first) || visited.Contains(first))
				{
					continue;
				}
				var current = first;
				var ring = new List<GrammarWaveEdge>();
				do
				{
					_token.ThrowIfCancellationRequested();
					if (!visited.Add(current))
					{
						throw new InvalidOperationException("The wavefront contains a non-manifold junction.");
					}
					var edge = pieces[current];
					ring.Add(edge);
					double best = double.PositiveInfinity;
					(int Start, int End) next = default;
					foreach (var candidate in order)
					{
						if (candidate.Start != current.End || !pieces.TryGetValue(candidate, out var outgoing))
						{
							continue;
						}
						double angle = Math.Atan2(Cross(outgoing.Direction, -edge.Direction), math.dot(outgoing.Direction, -edge.Direction));
						if (angle < 0)
						{
							angle += Math.PI * 2;
						}
						if (angle < best)
						{
							best = angle;
							next = candidate;
						}
					}
					if (double.IsInfinity(best))
					{
						throw new InvalidOperationException("The wavefront contains an open contour.");
					}
					current = next;
				}
				while (current != first);
				MergeCollinear(ring);
				_rings.Add(ring);
				_front.AddRange(ring);
			}
		}

		private static double3 Lift(double2 point, double time)
		{
			return new double3(point.x, time, point.y);
		}

		private static double Cross(double2 a, double2 b)
		{
			return a.x * b.y - a.y * b.x;
		}
	}
}

using System;
using System.Collections.Generic;
using System.Threading;
using PCG.Attributes;
using PCG.Collections;
using Unity.Mathematics;

namespace PCG.Octree
{
	internal sealed class SweptSpherePruner
	{
		private readonly CancellationToken _ct;
		private readonly float _gap;
		private readonly List<SweptSphere> _ordered;
		private readonly int _fixedCount;
		private readonly global::Octree.BoundsOctree<int> _index;
		private readonly List<int>[] _edges;
		private readonly List<List<int>> _components = new();

		public readonly List<SweptSphere> Source;
		public int BlockCount => (Source.Count + 127) / 128;
		public int ComponentCount => _components.Count;

		public SweptSpherePruner(SweptSphereReader reader, IReadOnlyList<PcgElement> points,
			IReadOnlyList<PcgElement> obstacles, float clearance, CancellationToken ct)
		{
			if (!math.isfinite(clearance) || clearance < 0)
			{
				throw new ArgumentException("Clearance must be finite and non-negative.");
			}

			_ct = ct;
			_gap = clearance;
			_ordered = reader.Read(obstacles, true, ct);
			_fixedCount = _ordered.Count;
			Source = reader.Read(points, false, ct);
			_ordered.AddRange(Source);
			_ordered.Sort(_fixedCount, Source.Count, Comparer<SweptSphere>.Create(SweptSphere.Compare));
			_edges = new List<int>[_ordered.Count];
			if (Source.Count == 0)
			{
				return;
			}

			var area = _ordered[0].Bounds(clearance);
			foreach (var entry in _ordered)
			{
				ct.ThrowIfCancellationRequested();
				area.Encapsulate(entry.Bounds(clearance));
			}
			float size = math.max(1f, math.cmax((float3)area.size) * 1.01f);
			if (!math.isfinite(size))
			{
				throw new ArgumentException("The motion envelopes exceed the octree range.");
			}
			_index = new global::Octree.BoundsOctree<int>(size, area.center, math.max(size / 65536, 0.001f), 1.25f);
			for (int i = 0; i < _ordered.Count; i++)
			{
				ct.ThrowIfCancellationRequested();
				_index.Add(i, _ordered[i].Bounds(0));
			}
		}

		public void FindConflicts(int block)
		{
			var hits = new List<int>();
			int start = _fixedCount + block * 128;
			int end = math.min(_ordered.Count, start + 128);
			for (int i = start; i < end; i++)
			{
				_ct.ThrowIfCancellationRequested();
				var item = _ordered[i];
				hits.Clear();
				_index.GetCollidingNonAlloc(hits, item.Bounds(_gap));
				hits.Sort();
				foreach (int j in hits)
				{
					if (j >= i)
					{
						break;
					}
					var other = _ordered[j];
					double required = (double)item.Radius + other.Radius + _gap;
					if (item.DistanceSquared(other, out _, out _) >= required * required)
					{
						continue;
					}
					if (other.Fixed)
					{
						item.Blocker = other;
						break;
					}
					(_edges[i] ??= new List<int>()).Add(j);
					if (j == _fixedCount && _fixedCount == 0)
					{
						break;
					}
				}
			}
		}

		public void Group()
		{
			var parents = new int[_ordered.Count];
			int Root(int i)
			{
				while (parents[i] != i)
				{
					parents[i] = parents[parents[i]];
					i = parents[i];
				}
				return i;
			}

			for (int i = _fixedCount; i < parents.Length; i++)
			{
				_ct.ThrowIfCancellationRequested();
				parents[i] = i;
				if (_edges[i] == null)
				{
					continue;
				}
				foreach (int j in _edges[i])
				{
					int a = Root(i);
					int b = Root(j);
					parents[math.max(a, b)] = math.min(a, b);
				}
			}

			var groups = new Dictionary<int, List<int>>();
			for (int i = _fixedCount; i < parents.Length; i++)
			{
				if (_edges[i] == null)
				{
					continue;
				}
				int root = Root(i);
				if (!groups.TryGetValue(root, out var component))
				{
					component = new List<int>();
					_components.Add(component);
					groups.Add(root, component);
				}
				component.Add(i);
			}
		}

		public void Select(int component)
		{
			foreach (int i in _components[component])
			{
				_ct.ThrowIfCancellationRequested();
				foreach (int j in _edges[i])
				{
					if (_ordered[j].Blocker == null)
					{
						_ordered[i].Blocker = _ordered[j];
						break;
					}
				}
			}
		}

		public void MakeReport(PcgAttributeSet report, out SweptSphere nearest)
		{
			nearest = null;
			double minimum = double.PositiveInfinity;
			var loserElement = report.EnsureColumn<int>("loserElement").Values;
			var loserRow = report.EnsureColumn<int>("loserRow").Values;
			var winnerFixed = report.EnsureColumn<bool>("winnerFixed").Values;
			var winnerElement = report.EnsureColumn<int>("winnerElement").Values;
			var winnerRow = report.EnsureColumn<int>("winnerRow").Values;
			var distances = report.EnsureColumn<float>("distance").Values;
			var deficits = report.EnsureColumn<float>("deficit").Values;
			foreach (var item in Source)
			{
				_ct.ThrowIfCancellationRequested();
				var winner = item.Blocker;
				if (winner == null)
				{
					continue;
				}

				double distance = math.sqrt(item.DistanceSquared(winner, out _, out _));
				if (distance < minimum)
				{
					nearest = item;
					minimum = distance;
				}

				int row = report.AddRow();
				loserElement[row] = item.Element;
				loserRow[row] = item.Row;
				winnerFixed[row] = winner.Fixed;
				winnerElement[row] = winner.Element;
				winnerRow[row] = winner.Row;
				distances[row] = (float)distance;
				deficits[row] = (float)((double)item.Radius + winner.Radius + _gap - distance);
			}
		}
	}
}

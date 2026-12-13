using System;
using System.Collections.Generic;
using System.Threading;
using Octree;
using PCG.Collections;
using PCG.Points;
using Unity.Mathematics;
using UnityEngine;

namespace PCG.Octree
{
	internal sealed class OctreeNeighborSearch
	{
		private const int BlockSize = 4096;

		private readonly OctreePointRow[] _points;
		private readonly OctreePointRow[] _others;
		private readonly BoundsOctree<int> _external;
		private readonly PcgOctreeCoincident _coincident;
		private readonly bool _selfPrune;
		private readonly CancellationToken _ct;

		public readonly bool[] Near;
		public readonly Bounds Bounds;
		public int BlockCount => _external == null || _points.Length == 0 ? 0 : 1 + (_points.Length - 1) / BlockSize;

		public OctreeNeighborSearch(IReadOnlyList<PcgElement> points, IReadOnlyList<PcgElement> others,
			float radius, bool useScale, PcgOctreeCoincident coincident, bool selfPrune,
			float3 center, float size, string address, CancellationToken ct)
		{
			_coincident = coincident;
			_selfPrune = selfPrune;
			_ct = ct;
			_points = Flatten(points, nameof(PointsNearPointsOctreeNode.Points), radius, useScale);
			_others = Flatten(others, nameof(PointsNearPointsOctreeNode.OtherPoints), 0f, false);
			Near = new bool[_points.Length];
			Bounds = new Bounds(center, Vector3.one * size);

			if (_others.Length > 0 && _points.Length > 0)
			{
				_external = CreateTree(_others.Length);
				for (int i = 0; i < _others.Length; i++)
				{
					CheckCancellation(i);
					_external.Add(i, new Bounds(_others[i].Position, Vector3.zero));
				}
			}

			OctreePointRow[] Flatten(IReadOnlyList<PcgElement> inputs, string port, float distance, bool scale)
			{
				int count = 0;
				foreach (var element in inputs)
				{
					count = checked(count + ((PcgPointCloud)element.Data).Count);
				}

				var rows = new OctreePointRow[count];
				int index = 0;
				for (int e = 0; e < inputs.Count; e++)
				{
					var cloud = (PcgPointCloud)inputs[e].Data;
					if (cloud.Count != cloud.Attributes.Count)
					{
						throw new ArgumentException($"{address}.{port}[{e}] row {math.min(cloud.Count, cloud.Attributes.Count)}: point and attribute counts differ.");
					}

					for (int row = 0; row < cloud.Count; row++)
					{
						CheckCancellation(index);
						var point = cloud[row];
						float effective = scale ? distance * math.abs(point.Scale) : distance;
						if (!math.all(math.isfinite(point.Position)) || !math.isfinite(effective))
						{
							throw new ArgumentException($"{address}.{port}[{e}] row {row}: position and effective radius must be finite.");
						}

						size = math.max(size, 2f * math.cmax(math.abs(point.Position - center)));
						if (!math.isfinite(size))
						{
							throw new ArgumentException($"{address}.{port}[{e}] row {row}: position is too far from WorldCenter.");
						}
						rows[index++] = new OctreePointRow(inputs[e], row, point.Position, effective);
					}
				}
				return rows;
			}
		}

		public void MarkExternal(int block)
		{
			int start = block * BlockSize;
			int end = start + math.min(BlockSize, _points.Length - start);
			var candidates = new List<int>();
			for (int i = start; i < end; i++)
			{
				CheckCancellation(i);
				Near[i] = HasNeighbor(_points[i], _external, _others, candidates);
			}
		}

		public void PruneAccepted()
		{
			if (!_selfPrune || _points.Length == 0)
			{
				return;
			}

			var accepted = CreateTree(_points.Length);
			var candidates = new List<int>();
			for (int i = 0; i < _points.Length; i++)
			{
				CheckCancellation(i);
				if (Near[i])
				{
					continue;
				}

				if (HasNeighbor(_points[i], accepted, _points, candidates))
				{
					Near[i] = true;
				}
				else
				{
					accepted.Add(i, new Bounds(_points[i].Position, Vector3.zero));
				}
			}
		}

		private BoundsOctree<int> CreateTree(int count)
		{
			float size = Bounds.size.x;
			float minSize = math.clamp(size / math.sqrt(count) * 2.5f, math.min(0.5f, size), size);
			return new BoundsOctree<int>(size, Bounds.center, minSize, 1f);
		}

		private bool HasNeighbor(in OctreePointRow point, BoundsOctree<int> tree, OctreePointRow[] rows, List<int> candidates)
		{
			var query = new Bounds { center = point.Position, extents = Vector3.one * point.Radius };
			if (!tree.GetCollidingNonAlloc(candidates, query))
			{
				return false;
			}

			double radiusSq = (double)point.Radius * point.Radius;
			for (int i = 0; i < candidates.Count; i++)
			{
				CheckCancellation(i);
				ref readonly var other = ref rows[candidates[i]];
				if (_coincident == PcgOctreeCoincident.ExcludeSameRow &&
					ReferenceEquals(point.Origin, other.Origin) && point.Row == other.Row)
				{
					continue;
				}
				if (_coincident == PcgOctreeCoincident.IgnoreEqualPosition && point.Position.Equals(other.Position))
				{
					continue;
				}
				if (math.lengthsq((double3)point.Position - (double3)other.Position) <= radiusSq)
				{
					return true;
				}
			}
			return false;
		}

		private void CheckCancellation(int index)
		{
			if ((index & 1023) == 0)
			{
				_ct.ThrowIfCancellationRequested();
			}
		}
	}
}

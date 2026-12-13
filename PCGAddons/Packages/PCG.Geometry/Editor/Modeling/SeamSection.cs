using System.Collections.Generic;
using Unity.Mathematics;

namespace PCG.Geometry
{
	internal sealed class SeamSection
	{
		private const double Tolerance = 1e-7;
		private readonly GeometryMesh _mesh;
		private readonly SurfaceHeightIndex _index;
		private readonly SeamTile[] _tiles;
		private readonly double _radius;
		private readonly float4 _limits;
		private readonly GeometryWork _work;
		private readonly HashSet<int> _faces = new();
		private readonly List<double> _cuts = new();
		private readonly List<(double lo, double hi, int2 cell)> _ground = new();
		private readonly List<(double lo, double hi, int face, double height, double slope, double3 normal)> _patch = new();

		public SeamSection(GeometryMesh mesh, SurfaceHeightIndex index, SeamTile[] tiles, float radius, float4 limits, GeometryWork work)
		{
			_mesh = mesh;
			_index = index;
			_tiles = tiles;
			_radius = radius;
			_limits = limits;
			_work = work;
		}

		public SeamResult Measure(SeamSample s)
		{
			_work.Step();
			var result = new SeamResult { Cell = new int2(-1), Tile = -1, Triangle = -1 };
			var offset = new double3(s.Direction.x, 0, s.Direction.y) * _radius;
			_index.Collect(s.Center - offset, s.Center + offset, _faces, _work);
			_patch.Clear();
			foreach (int first in _faces)
			{
				_work.Step();
				Intersect(s, first);
			}
			_patch.Sort((a, b) => a.lo != b.lo ? a.lo.CompareTo(b.lo) : a.face.CompareTo(b.face));
			for (int i = 0; i < _patch.Count; i++)
			{
				var a = _patch[i];
				for (int j = i + 1; j < _patch.Count && _patch[j].lo <= a.hi + Tolerance; j++)
				{
					_work.Step();
					var b = _patch[j];
					double h = a.height - b.height;
					double slope = a.slope - b.slope;
					if (math.abs(h + slope * b.lo) > 1e-5 || math.abs(h + slope * math.min(a.hi, b.hi)) > 1e-5)
					{
						result.Triangle = b.face;
						result.Fail("Ambiguous");
						return result;
					}
				}
			}
			double2 patch = Nearest(_patch.Count, false);
			for (int i = 0; i < _tiles.Length; i++)
			{
				var tile = _tiles[i];
				if (!tile.Contains(s.Center.xz))
				{
					continue;
				}
				var part = new SeamResult { Cell = new int2(-1), Tile = i, Triangle = -1 };
				CheckTile(tile, ref part);
				if (result.Tile < 0 || part.Score > result.Score ||
					part.Score == result.Score && part.HeightGap > result.HeightGap)
				{
					result = part;
				}
			}
			if (result.Tile < 0)
			{
				result.Fail("OutsideTerrain");
			}
			return result;

			void CheckTile(SeamTile tile, ref SeamResult part)
			{
				s.Grid(tile, _radius, _cuts, _work);
				_ground.Clear();
				for (int i = 1; i < _cuts.Count; i++)
				{
					_work.Step();
					double lo = _cuts[i - 1];
					double hi = _cuts[i];
					if (hi > lo + Tolerance && tile.TryCell(s.At((lo + hi) / 2), false, out int2 cell))
					{
						_ground.Add((lo, hi, cell));
					}
				}
				if (_ground.Count == 0 || _patch.Count == 0)
				{
					part.Fail(_ground.Count == 0 ? "MissingTerrain" : "MissingPatch");
					return;
				}
				double2 terrain = Nearest(_ground.Count, true);
				double low = math.max(patch.x, terrain.x);
				double high = math.min(patch.y, terrain.y);
				part.Overlap = (float)math.max(0, high - low);
				part.LateralGap = (float)math.max(0, low - high);
				double onPatch = math.clamp(math.clamp(0.0, terrain.x, terrain.y), patch.x, patch.y);
				double onTerrain = math.clamp(onPatch, terrain.x, terrain.y);
				foreach (var g in _ground)
				{
					if (g.lo <= onTerrain + Tolerance && g.hi >= onTerrain - Tolerance)
					{
						part.Cell = g.cell;
						break;
					}
				}
				float height = tile.Height(s.At(onTerrain), part.Cell, out var normal);
				foreach (var p in _patch)
				{
					if (p.lo > onPatch + Tolerance || p.hi < onPatch - Tolerance)
					{
						continue;
					}
					float angle = (float)math.degrees(math.acos(math.clamp(math.dot(p.normal, math.normalize((double3)normal)), -1, 1)));
					if (part.Triangle < 0 || angle > part.Angle)
					{
						part.Angle = angle;
						part.HeightGap = (float)math.abs(height - (p.height + p.slope * onPatch));
						part.Triangle = p.face;
					}
				}
				part.Compare(part.LateralGap, _limits.y, "LateralGap");
				part.Compare(part.HeightGap, _limits.x, "HeightGap");
				part.Compare(part.Angle, _limits.w, "NormalAngle");
				if (part.Overlap + 1e-6f < _limits.z)
				{
					part.Compare(_limits.z, part.Overlap, "Overlap");
				}
			}
		}

		private double2 Nearest(int count, bool terrain)
		{
			double best = double.PositiveInfinity;
			double2 result = default;
			for (int i = 0; i < count;)
			{
				_work.Step();
				double lo = terrain ? _ground[i].lo : _patch[i].lo;
				double hi = terrain ? _ground[i].hi : _patch[i].hi;
				i++;
				while (i < count && (terrain ? _ground[i].lo : _patch[i].lo) <= hi + Tolerance)
				{
					hi = math.max(hi, terrain ? _ground[i].hi : _patch[i].hi);
					i++;
				}
				double distance = math.abs(math.clamp(0.0, lo, hi));
				if (distance < best || terrain && distance == best)
				{
					best = distance;
					result = new double2(lo, hi);
				}
			}
			return result;
		}

		private void Intersect(SeamSample s, int first)
		{
			double3 a = (float3)_mesh.Vertices[_mesh.Triangles[first]];
			double3 b = (float3)_mesh.Vertices[_mesh.Triangles[first + 1]];
			double3 c = (float3)_mesh.Vertices[_mesh.Triangles[first + 2]];
			double lo = -_radius;
			double hi = _radius;
			var n = math.cross(b - a, c - a);
			double sign = -math.sign(n.y);
			if (!Clip(a.xz, b.xz) || !Clip(b.xz, c.xz) || !Clip(c.xz, a.xz) || hi <= lo + Tolerance)
			{
				return;
			}
			double height = a.y - math.dot(n.xz, s.Center.xz - a.xz) / n.y;
			double slope = -math.dot(n.xz, s.Direction) / n.y;
			_patch.Add((lo, hi, first / 3, height, slope, math.normalize(n * -sign)));

			bool Clip(double2 from, double2 to)
			{
				double value = SeamRing.Cross(to - from, s.Center.xz - from) * sign;
				double slope = SeamRing.Cross(to - from, s.Direction) * sign;
				if (math.abs(slope) < 1e-12)
				{
					return value >= -1e-10;
				}
				double t = -value / slope;
				if (slope > 0)
				{
					lo = math.max(lo, t);
				}
				else
				{
					hi = math.min(hi, t);
				}
				return hi >= lo;
			}
		}
	}
}

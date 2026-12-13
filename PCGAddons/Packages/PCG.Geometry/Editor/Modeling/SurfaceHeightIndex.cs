using System;
using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;

namespace PCG.Geometry
{
	public sealed class SurfaceHeightIndex
	{
		private const double Epsilon = 1e-8;
		private readonly GeometryWork _work;
		private readonly double3 _origin;
		private readonly double3 _right;
		private readonly double3 _up;
		private readonly double3 _normal;
		private readonly double2 _min;
		private readonly double2 _factor;
		private readonly double3[] _vertices;
		private readonly int[] _indices;
		private readonly List<int>[][] _levels;

		public SurfaceHeightIndex(GeometryMesh mesh, double3 normal, Vector3 origin, GeometryWork work)
		{
			_work = work;
			_normal = normal;
			_origin = new double3(origin.x, origin.y, origin.z);
			var reference = math.abs(normal.y) < 0.9 ? new double3(0, 1, 0) : new double3(1, 0, 0);
			_right = math.normalize(math.cross(reference, normal));
			_up = math.cross(normal, _right);
			_vertices = new double3[mesh.Vertices.Length];
			_indices = mesh.Triangles;
			var min = new double2(double.PositiveInfinity);
			var max = new double2(double.NegativeInfinity);
			for (int i = 0; i < _vertices.Length; i++)
			{
				work.Step();
				var point = Project((float3)mesh.Vertices[i]);
				_vertices[i] = point;
				min = math.min(min, point.xy);
				max = math.max(max, point.xy);
			}

			int finest = 0;
			while (finest < 9 && 1 << (finest * 2) < mesh.Count)
			{
				finest++;
			}
			_levels = new List<int>[finest + 1][];
			_min = min;
			_factor = (1 << finest) / math.max(max - min, new double2(1e-15));
			var margin = Epsilon * (max - min);
			for (int i = 0; i < _indices.Length; i += 3)
			{
				work.Step();
				var a = _vertices[_indices[i]].xy;
				var b = _vertices[_indices[i + 1]].xy;
				var c = _vertices[_indices[i + 2]].xy;
				if (math.abs(Cross(b - a, c - a)) <= 1e-12 * math.length(b - a) * math.length(c - a))
				{
					continue;
				}
				var lo = Cell(math.min(a, math.min(b, c)) - margin);
				var hi = Cell(math.max(a, math.max(b, c)) + margin);
				int level = finest;
				while (hi.x - lo.x > 1 || hi.y - lo.y > 1)
				{
					lo >>= 1;
					hi >>= 1;
					level--;
				}
				int size = 1 << level;
				var bins = _levels[level] ??= new List<int>[size * size];
				for (int y = lo.y; y <= hi.y; y++)
				{
					for (int x = lo.x; x <= hi.x; x++)
					{
						var bin = bins[y * size + x] ??= new List<int>();
						bin.Add(i);
					}
				}
			}
		}

		public bool TrySample(Vector3 source, out double height)
		{
			return TrySample(source, out height, out _);
		}

		public bool TrySample(Vector3 source, out double height, out int triangle)
		{
			return TryRange((float3)source, _work, out _, out height, out triangle);
		}

		public bool TryRange(double3 source, GeometryWork work, out double lowest, out double height, out int triangle)
		{
			var point = Project(source).xy;
			var cell = Cell(point);
			height = double.NegativeInfinity;
			lowest = double.PositiveInfinity;
			triangle = -1;
			for (int level = _levels.Length - 1; level >= 0; level--)
			{
				var bin = _levels[level]?[(cell.y << level) + cell.x];
				cell >>= 1;
				if (bin == null)
				{
					continue;
				}
				foreach (int i in bin)
				{
					work.Step();
					var a = _vertices[_indices[i]];
					var b = _vertices[_indices[i + 1]];
					var c = _vertices[_indices[i + 2]];
					var delta = point - a.xy;
					double inverse = 1.0 / Cross(b.xy - a.xy, c.xy - a.xy);
					double u = Cross(delta, c.xy - a.xy) * inverse;
					double v = Cross(b.xy - a.xy, delta) * inverse;
					if (u >= -Epsilon && v >= -Epsilon && u + v <= 1.0 + Epsilon)
					{
						double candidate = a.z + (b.z - a.z) * u + (c.z - a.z) * v;
						lowest = math.min(lowest, candidate);
						if (candidate > height || candidate == height && i / 3 < triangle)
						{
							height = candidate;
							triangle = i / 3;
						}
					}
				}
			}
			return height > double.NegativeInfinity;
		}

		internal void Collect(double3 start, double3 end, HashSet<int> faces, GeometryWork work)
		{
			faces.Clear();
			var a = Cell(Project(start).xy);
			var b = Cell(Project(end).xy);
			var min = math.min(a, b);
			var max = math.max(a, b);
			for (int level = _levels.Length - 1; level >= 0; level--)
			{
				var bins = _levels[level];
				if (bins != null)
				{
					for (int y = min.y; y <= max.y; y++)
					{
						for (int x = min.x; x <= max.x; x++)
						{
							work.Step();
							var bin = bins[(y << level) + x];
							if (bin == null)
							{
								continue;
							}
							foreach (int index in bin)
							{
								work.Step();
								faces.Add(index);
							}
						}
					}
				}
				min >>= 1;
				max >>= 1;
			}
		}

		private double3 Project(double3 position)
		{
			var p = position - _origin;
			if (!math.all(math.isfinite(p)))
			{
				throw new ArgumentException("Projection needs finite coordinates.");
			}
			return new double3(math.dot(p, _right), math.dot(p, _up), math.dot(p, _normal));
		}

		private int2 Cell(double2 point)
		{
			double limit = (1 << (_levels.Length - 1)) - 1;
			return (int2)math.clamp((point - _min) * _factor, new double2(0), new double2(limit));
		}

		private static double Cross(double2 a, double2 b)
		{
			return a.x * b.y - a.y * b.x;
		}
	}
}

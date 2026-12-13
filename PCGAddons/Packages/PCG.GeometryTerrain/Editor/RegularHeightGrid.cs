using System;
using System.Collections.Generic;
using PCG.Geometry;
using Unity.Mathematics;
using UnityEngine;

namespace PCG.GeometryTerrain
{
	internal sealed class RegularHeightGrid
	{
		private const string Invalid = "Regular Bilinear needs one complete rectangular XZ grid with two triangles per cell. Use Triangle for other surfaces.";
		private readonly int _width;
		private readonly int _depth;
		private readonly float[] _heights;
		private readonly double2 _origin;
		private readonly double2x2 _inverse;

		public RegularHeightGrid(IReadOnlyList<Vector3> points, GeometryMesh world, GeometryWork work)
		{
			var xs = new SortedSet<float>();
			var zs = new SortedSet<float>();
			foreach (var point in points)
			{
				work.Step();
				xs.Add(point.x);
				zs.Add(point.z);
			}
			_width = xs.Count;
			_depth = zs.Count;
			if (_width < 2 || _depth < 2 || (long)_width * _depth != points.Count ||
				world.Count != 2 * (_width - 1) * (_depth - 1))
			{
				throw new ArgumentException(Invalid);
			}
			var xSlots = Index(xs, work);
			var zSlots = Index(zs, work);
			var slots = new int[points.Count];
			var positions = new double2[points.Count];
			_heights = new float[points.Count];
			Array.Fill(_heights, float.NaN);
			for (int i = 0; i < slots.Length; i++)
			{
				work.Step();
				int slot = zSlots[points[i].z] * _width + xSlots[points[i].x];
				if (!float.IsNaN(_heights[slot]))
				{
					throw new ArgumentException($"Duplicate XZ vertex {i}. {Invalid}");
				}
				slots[i] = slot;
				var vertex = world.Vertices[i];
				_heights[slot] = vertex.y;
				positions[slot] = new double2(vertex.x, vertex.z);
			}
			_origin = positions[0];
			double2 stepX = (positions[_width - 1] - _origin) / (_width - 1);
			double2 stepZ = (positions[positions.Length - _width] - _origin) / (_depth - 1);
			var basis = new double2x2(stepX, stepZ);
			if (math.abs(math.determinant(basis)) <= 1e-12 * math.length(stepX) * math.length(stepZ))
			{
				throw new ArgumentException("The world grid projects to a line.");
			}
			_inverse = math.inverse(basis);
			for (int i = 0; i < positions.Length; i++)
			{
				work.Step();
				var expected = _origin + stepX * (i % _width) + stepZ * (i / _width);
				if (math.distance(positions[i], expected) > 8e-7 * math.max(1, math.length(expected)))
				{
					throw new ArgumentException($"Projected grid vertex {i} is misaligned. Use Triangle for tilted or distorted grids.");
				}
			}
			var halves = new byte[(_width - 1) * (_depth - 1)];
			for (int i = 0; i < world.Triangles.Length; i += 3)
			{
				work.Step();
				int a = slots[world.Triangles[i]];
				int b = slots[world.Triangles[i + 1]];
				int c = slots[world.Triangles[i + 2]];
				int x = math.min(a % _width, math.min(b % _width, c % _width));
				int z = math.min(a, math.min(b, c)) / _width;
				if (a == b || b == c || c == a || x >= _width - 1 || z >= _depth - 1)
				{
					throw new ArgumentException(Invalid);
				}
				int face = Corner(a) | Corner(b) | Corner(c);
				int cell = z * (_width - 1) + x;
				int first = halves[cell];
				if (first != 0 && ((first | face) != 15 || (first & face) != 6 && (first & face) != 9))
				{
					throw new ArgumentException($"Overlapping or missing triangles in cell ({x}, {z}).");
				}
				halves[cell] = (byte)(first | face);
				int Corner(int slot)
				{
					int dx = slot % _width - x;
					int dz = slot / _width - z;
					if (dx > 1 || dz > 1)
					{
						throw new ArgumentException(Invalid);
					}
					return 1 << (dx + dz * 2);
				}
			}
			foreach (var face in halves)
			{
				work.Step();
				if (face != 15)
				{
					throw new ArgumentException(Invalid);
				}
			}
		}

		private static Dictionary<float, int> Index(SortedSet<float> sorted, GeometryWork work)
		{
			double spacing = ((double)sorted.Max - sorted.Min) / (sorted.Count - 1);
			var result = new Dictionary<float, int>(sorted.Count);
			foreach (float value in sorted)
			{
				work.Step();
				double expected = sorted.Min + spacing * result.Count;
				if (math.abs(expected - value) > math.max(1e-6 * spacing, math.abs(expected) * 3e-7))
				{
					throw new ArgumentException(Invalid);
				}
				result.Add(value, result.Count);
			}
			return result;
		}

		public bool TrySample(double2 position, out double value)
		{
			var uv = math.mul(_inverse, position - _origin);
			double2 last = new(_width - 1, _depth - 1);
			if (math.any(uv < -1e-5) || math.any(uv > last + 1e-5))
			{
				value = 0;
				return false;
			}
			uv = math.clamp(uv, 0, last);
			int x = math.min((int)uv.x, _width - 2);
			int z = math.min((int)uv.y, _depth - 2);
			int i = z * _width + x;
			double bottom = math.lerp(_heights[i], _heights[i + 1], uv.x - x);
			double top = math.lerp(_heights[i + _width], _heights[i + _width + 1], uv.x - x);
			value = math.lerp(bottom, top, uv.y - z);
			return true;
		}
	}
}

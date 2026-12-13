using System;
using System.Collections.Generic;
using System.Threading;
using PCG.Terrains;
using Unity.Mathematics;
using UnityEngine;

namespace PCG.Geometry
{
	internal sealed class SeamTile
	{
		private const int Block = 32;
		private readonly PcgTerrainSource _source;
		private readonly double2 _origin;
		private readonly double2 _spacing;
		private readonly int _size;
		private readonly HashSet<int2> _required = new();
		private readonly Dictionary<int2, (bool[,] holes, PcgTerrainSampler heights)> _data = new();

		public SeamTile(PcgTerrainSource source)
		{
			if (source?.Data == null || source.HeightmapResolution != source.Data.heightmapResolution ||
				!math.all(math.isfinite(source.Origin)) || !math.all(math.isfinite(source.Size)) ||
				!math.all(source.Size > 0) || !math.all(source.Size == (float3)source.Data.size))
			{
				throw new ArgumentException("Invalid terrain source. Refresh the terrain inputs.");
			}
			_source = source;
			_size = source.HeightmapResolution - 1;
			_origin = source.Origin.xz;
			_spacing = (double2)source.Size.xz / _size;
		}

		public bool Contains(double2 point)
		{
			var grid = (point - _origin) / _spacing;
			return math.all(grid >= -1e-6) && math.all(grid <= _size + 1e-6);
		}

		public void Cuts(double2 origin, double2 direction, double from, double to, List<double> cuts, GeometryWork work)
		{
			var p = (origin - _origin) / _spacing;
			var d = direction / _spacing;
			for (int axis = 0; axis < 2; axis++)
			{
				if (math.abs(d[axis]) < 1e-12)
				{
					continue;
				}
				double a = p[axis] + d[axis] * from;
				double b = p[axis] + d[axis] * to;
				int start = (int)math.clamp(math.ceil(math.min(a, b)), 0, _size + 1);
				int end = (int)math.clamp(math.floor(math.max(a, b)), -1, _size);
				for (int i = start; i <= end; i++)
				{
					work.Step();
					double t = (i - p[axis]) / d[axis];
					double other = p[1 - axis] + t * d[1 - axis];
					if (t > from && t < to && other >= -1e-6 && other <= _size + 1e-6)
					{
						cuts.Add(t);
					}
				}
			}
		}

		public bool TryCell(double2 point, bool plan, out int2 cell)
		{
			var grid = (point - _origin) / _spacing;
			var lo = (int2)math.clamp(math.floor(grid - 1e-7), 0, _size);
			var hi = (int2)math.clamp(math.floor(grid + 1e-7), -1, _size - 1);
			for (int y = lo.y; y <= hi.y; y++)
			{
				for (int x = lo.x; x <= hi.x; x++)
				{
					cell = new int2(x, y);
					var key = cell / Block;
					if (plan)
					{
						_required.Add(key);
					}
					else if (_data[key].holes[y % Block, x % Block])
					{
						return true;
					}
				}
			}
			cell = new int2(-1);
			return false;
		}

		public IEnumerable<int2> Blocks => _required;

		public void Capture(int2 key, CancellationToken ct)
		{
			int2 p = key * Block;
			int2 extent = math.min(new int2(Block), _size - p);
			var rect = new RectInt(p.x, p.y, extent.x + 1, extent.y + 1);
			var heights = PcgTerrainSampler.Capture(_source, rect, default, ct);
			var holes = _source.Data.GetHoles(p.x, p.y, extent.x, extent.y);
			_data.Add(key, (holes, heights));
		}

		public float Height(double2 position, int2 cell, out float3 normal)
		{
			var heights = _data[cell / Block].heights;
			float3 p = new((float)position.x, 0, (float)position.y);
			normal = heights.NormalAt(p);
			return heights.HeightAt(p);
		}
	}
}

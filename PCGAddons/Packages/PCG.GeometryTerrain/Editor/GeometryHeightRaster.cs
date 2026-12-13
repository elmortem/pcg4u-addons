using System;
using System.Threading;
using PCG.Geometry;
using PCG.Points;
using PCG.Terrain;
using Unity.Mathematics;
using UnityEngine;

namespace PCG.GeometryTerrain
{
	internal sealed class GeometryHeightRaster
	{
		private readonly PcgTerrainGrid _grid;
		private readonly RegularHeightGrid _regular;
		private readonly SurfaceHeightIndex _index;
		private readonly HeightOverlap _overlap;
		private readonly HeightOutOfRange _range;
		private readonly float _floor;
		private readonly float _ceiling;
		private readonly CancellationToken _ct;
		private readonly byte[] _issues;
		private readonly float[] _samples;
		private readonly float[] _mask;
		private readonly RectInt _window;
		public int Rows => _window.height;
		public int Count { get; private set; }
		public float Minimum { get; private set; } = float.PositiveInfinity;
		public float Maximum { get; private set; } = float.NegativeInfinity;

		public GeometryHeightRaster(SurfaceSnapshot input, HeightSampling sampling, HeightOverlap overlap,
			HeightOutOfRange range, Vector3 origin, Vector3 size, int resolution, CancellationToken ct)
		{
			_grid = PcgTerrainGrid.Create(origin.x, origin.z, size.x, size.z, resolution, false);
			_floor = origin.y;
			_ceiling = origin.y + size.y;
			if (!float.IsFinite(_floor) || !float.IsFinite(_ceiling) || _ceiling <= _floor)
			{
				throw new ArgumentException("Terrain must have a positive, finite world height range.");
			}
			_ct = ct;
			_overlap = overlap;
			_range = range;
			var work = new GeometryWork(ct);
			var world = input.World(work);
			if (world.Vertices.Length > 0)
			{
				if (sampling == HeightSampling.RegularBilinear)
				{
					_regular = new RegularHeightGrid(input.LocalVertices, world, work);
				}
				else
				{
					_index = new SurfaceHeightIndex(world, new double3(0, 1, 0), Vector3.zero, work);
				}
				var lo = new double2(double.PositiveInfinity);
				var hi = new double2(double.NegativeInfinity);
				foreach (var p in world.Vertices)
				{
					work.Step();
					var xz = new double2((p.x - _grid.OriginX) / _grid.SpacingX, (p.z - _grid.OriginZ) / _grid.SpacingZ);
					lo = math.min(lo, xz);
					hi = math.max(hi, xz);
				}
				var begin = (int2)math.clamp(math.floor(lo), 0, resolution);
				var end = (int2)math.clamp(math.ceil(hi) + 1, 0, resolution);
				if (math.all(end > begin))
				{
					_window = new RectInt(begin.x, begin.y, end.x - begin.x, end.y - begin.y);
				}
			}
			int length = checked(_window.width * _window.height);
			_samples = new float[length];
			_mask = new float[length];
			_issues = new byte[length];
		}

		public void Row(int row)
		{
			var work = new GeometryWork(_ct);
			double z = _grid.WorldZ(_window.y + row);
			for (int i = 0; i < _window.width; i++)
			{
				work.Step();
				double x = _grid.WorldX(_window.x + i);
				int slot = row * _window.width + i;
				double height;
				if (_regular != null)
				{
					if (!_regular.TrySample(new double2(x, z), out height))
					{
						continue;
					}
				}
				else
				{
					if (!_index.TryRange(new double3(x, 0, z), work, out double low, out double high, out _))
					{
						continue;
					}
					if (high - low > 1e-6 && _overlap == HeightOverlap.Reject)
					{
						_issues[slot] = 1;
						_samples[slot] = (float)high;
						continue;
					}
					height = _overlap == HeightOverlap.Lowest ? low : high;
				}
				if (height < _floor - 1e-6 || height > _ceiling + 1e-6)
				{
					_issues[slot] = 2;
				}
				_samples[slot] = (float)math.clamp(height, _floor, _ceiling);
				_mask[slot] = 1;
			}
		}

		public PcgTerrainLayerPayload Finish(PcgTerrainOrder order, float opacity, PcgPointCloud problems, float4x4 inverse)
		{
			var work = new PcgTerrainWork(_ct);
			var xs = problems.Attributes.EnsureColumn<int>("gridX").Values;
			var zs = problems.Attributes.EnsureColumn<int>("gridZ").Values;
			var reasons = problems.Attributes.EnsureManagedColumn<string>("reason").Values;
			for (int i = 0; i < _samples.Length; i++)
			{
				work.Step();
				if (_mask[i] > 0)
				{
					Count++;
					Minimum = math.min(Minimum, _samples[i]);
					Maximum = math.max(Maximum, _samples[i]);
				}
				if (_issues[i] == 0)
				{
					continue;
				}
				int x = _window.x + i % _window.width;
				int z = _window.y + i / _window.width;
				if (_issues[i] == 2 && _range == HeightOutOfRange.Error)
				{
					throw new ArgumentOutOfRangeException(nameof(order), $"Layer {order.Id}, sample ({x}, {z}) is outside [{_floor}, {_ceiling}] m. Adjust the surface or select Clamp.");
				}
				int row = problems.Count;
				var p = new float3((float)_grid.WorldX(x), _samples[i], (float)_grid.WorldZ(z));
				problems.Add(new PointData { Position = math.transform(inverse, p), Normal = math.up(), Scale = 1, Density = 1 });
				xs[row] = x;
				zs[row] = z;
				reasons[row] = _issues[i] == 1 ? "Overlap" : "Clamped";
			}
			if (Count == 0 || opacity == 0)
			{
				return PcgTerrainLayerPayload.Height(order, default, Array.Empty<float>(), Array.Empty<float>(), PcgTerrainHeightMode.Alpha, opacity, work);
			}
			return PcgTerrainLayerPayload.Height(order, _window, _samples, _mask, PcgTerrainHeightMode.Alpha, opacity, work);
		}

		public Vector3[] Lines()
		{
			var lines = new System.Collections.Generic.List<Vector3>();
			int step = math.max(1, math.max(_window.width, _window.height) / 48);
			for (int z = 0; z < _window.height; z += step)
			{
				for (int x = 0; x < _window.width; x += step)
				{
					if (_mask[z * _window.width + x] == 0)
					{
						continue;
					}
					Edge(x, z, math.min(x + step, _window.width - 1), z);
					Edge(x, z, x, math.min(z + step, _window.height - 1));
				}
			}
			return lines.ToArray();

			Vector3 Point(int x, int z) => new((float)_grid.WorldX(x + _window.x), _samples[z * _window.width + x], (float)_grid.WorldZ(z + _window.y));
			void Edge(int x, int z, int x2, int z2)
			{
				if (_mask[z2 * _window.width + x2] > 0)
				{
					lines.Add(Point(x, z));
					lines.Add(Point(x2, z2));
				}
			}
		}
	}
}

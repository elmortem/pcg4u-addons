using Unity.Mathematics;

namespace PCG.Terrain
{
	internal sealed class BiomeWater
	{
		private const int Width = 32;
		private readonly float[,] _heights;
		private readonly float _level;
		private readonly float _range;
		private readonly float2 _step;
		private readonly float[,] _distance;
		private readonly int _size;
		public int Bands => (_size + Width - 1) / Width;

		public BiomeWater(float[,] heights, float2 step, float level, float range)
		{
			_heights = heights;
			_size = heights.GetLength(0);
			_distance = new float[_size, _size];
			_level = level;
			_range = range;
			_step = step;
		}

		public void Rows(int band, PcgTerrainWork work)
		{
			int end = math.min((band + 1) * Width, _size);
			for (int z = band * Width; z < end; z++)
			{
				float left = float.PositiveInfinity;
				for (int x = 0; x < _size; x++)
				{
					work.Step();
					left = _heights[z, x] <= _level ? 0 : left + 1;
					_distance[z, x] = left;
				}
				float right = float.PositiveInfinity;
				for (int x = _size - 1; x >= 0; x--)
				{
					work.Step();
					right = _heights[z, x] <= _level ? 0 : right + 1;
					float d = math.min(right, _distance[z, x]) * _step.x;
					_distance[z, x] = d * d;
				}
			}
		}

		public void Columns(int band, PcgTerrainWork work)
		{
			int end = math.min((band + 1) * Width, _size);
			var sites = new int[_size];
			var starts = new float[_size];
			var costs = new float[_size];
			float stride = _step.y * _step.y;
			for (int x = band * Width; x < end; x++)
			{
				int last = -1;
				for (int z = 0; z < _size; z++)
				{
					work.Step();
					float d = _distance[z, x];
					if (!math.isfinite(d))
					{
						continue;
					}
					float start = float.NegativeInfinity;
					while (last >= 0)
					{
						int p = sites[last];
						start = .5f * (z + p + (d - costs[last]) / ((z - p) * stride));
						if (start > starts[last])
						{
							break;
						}
						last--;
					}
					last++;
					sites[last] = z;
					costs[last] = d;
					starts[last] = last == 0 ? float.NegativeInfinity : start;
				}
				int current = 0;
				for (int z = 0; z < _size; z++)
				{
					work.Step();
					while (current < last && starts[current + 1] <= z)
					{
						current++;
					}
					float dz = (z - sites[current]) * _step.y;
					_distance[z, x] = last < 0 ? _range : math.sqrt(costs[current] + dz * dz);
				}
			}
		}

		public float Sample(int2 cell, float2 fraction)
		{
			float a = math.lerp(_distance[cell.y, cell.x], _distance[cell.y, cell.x + 1], fraction.x);
			float b = math.lerp(_distance[cell.y + 1, cell.x], _distance[cell.y + 1, cell.x + 1], fraction.x);
			return 1 - math.smoothstep(0, _range, math.lerp(a, b, fraction.y));
		}
	}
}

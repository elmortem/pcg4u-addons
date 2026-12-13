using System;
using UnityEngine;

namespace PCG.Terrain
{
	internal sealed class Runoff
	{
		private readonly WatershedGrid _grid;
		private readonly int[] _off;
		private readonly float[] _distance;
		private int[] _heap;
		private float[] _level;
		private readonly float[] _line;
		private int _count;

		public Runoff(WatershedGrid grid)
		{
			_grid = grid;
			int n = grid.N;
			_off = new[] { -1, 1, -n, n, -n - 1, n + 1, n - 1, 1 - n };
			float x = grid.Dx;
			float z = grid.Dz;
			float d = Mathf.Sqrt(x * x + z * z);
			_distance = new[] { x, x, z, z, d, d, d, d };
			_line = new float[n];
		}

		private void Push(int cell, float level)
		{
			_level[cell] = level;
			int i = _count++;
			while (i > 0)
			{
				int p = (i - 1) / 2;
				if (_level[_heap[p]] <= level)
				{
					break;
				}
				_heap[i] = _heap[p];
				i = p;
			}
			_heap[i] = cell;
		}

		private int Pop()
		{
			int result = _heap[0];
			int tail = _heap[--_count];
			int i = 0;
			while (2 * i + 1 < _count)
			{
				int child = 2 * i + 1;
				if (child + 1 < _count && _level[_heap[child + 1]] < _level[_heap[child]])
				{
					child++;
				}
				if (_level[tail] <= _level[_heap[child]])
				{
					break;
				}
				_heap[i] = _heap[child];
				i = child;
			}
			_heap[i] = tail;
			return result;
		}

		private int[] Drain(float[] surface, PcgTerrainWork work)
		{
			int n = _grid.N;
			_heap = new int[n * n];
			_level = new float[n * n];
			int last = _heap.Length;
			Array.Fill(_level, float.PositiveInfinity);
			for (int i = 0; i < _heap.Length; i++)
			{
				work.Step();
				if (IsOutlet(i))
				{
					Push(i, surface[i]);
				}
			}
			while (_count > 0)
			{
				work.Step();
				int i = Pop();
				_heap[--last] = i;
				for (int a = 0; a < 8; a++)
				{
					int j = i + _off[a];
					if ((uint)j >= _heap.Length || !float.IsPositiveInfinity(_level[j]))
					{
						continue;
					}
					float epsilon = Mathf.Max(.00001f, Mathf.Abs(_level[i]) * .00000025f);
					Push(j, Mathf.Max(surface[j], _level[i] + epsilon));
				}
			}
			return _heap;
		}

		public void Smooth(float[] field, float radius, PcgTerrainWork work)
		{
			int n = _grid.N;
			int rx = Mathf.FloorToInt(Mathf.Min(n - 1, radius / _grid.Dx + .5f));
			int rz = Mathf.FloorToInt(Mathf.Min(n - 1, radius / _grid.Dz + .5f));
			Filter(1, n, rx);
			Filter(n, 1, rz);
			Filter(1, n, rx);
			Filter(n, 1, rz);

			void Filter(int step, int stride, int r)
			{
				if (r <= 0)
				{
					return;
				}
				for (int line = 0; line < n; line++)
				{
					int start = line * stride;
					double sum = 0;
					for (int i = -r; i < n; i++)
					{
						work.Step();
						int enter = i + r;
						int leave = i - r - 1;
						if (enter < n)
						{
							sum += field[start + enter * step];
						}
						if (leave >= 0)
						{
							sum -= field[start + leave * step];
						}
						if (i >= 0)
						{
							int count = Mathf.Min(n - 1, enter) - Mathf.Max(0, i - r) + 1;
							_line[i] = (float)(sum / count);
						}
					}
					for (int i = 0; i < n; i++)
					{
						field[start + i * step] = _line[i];
					}
				}
			}
		}

		public void Apply(float cut, float catchment, float sediment, PcgTerrainWork work)
		{
			var weight = new float[8];
			var surface = (float[])_grid.Height.Clone();
			Smooth(surface, Mathf.Min(cut * .27f, Mathf.Sqrt(catchment) * .16f), work);
			int[] order = Drain(surface, work);
			var area = new float[order.Length];
			var load = new float[order.Length];
			var incision = area;
			var deposit = load;
			float cell = _grid.Dx * _grid.Dz;
			for (int p = 0; p < order.Length; p++)
			{
				work.Step();
				int i = order[p];
				if (IsOutlet(i))
				{
					incision[i] = deposit[i] = 0;
					continue;
				}
				float total = 0;
				float steep = 0;
				for (int k = 0; k < 8; k++)
				{
					int j = i + _off[k];
					float slope = Mathf.Max(0, (_level[i] - _level[j]) / _distance[k]);
					steep = Mathf.Max(steep, slope);
					weight[k] = slope;
				}
				if (steep <= 0)
				{
					incision[i] = deposit[i] = 0;
					continue;
				}
				float a = area[i] + cell;
				for (int k = 0; k < 8; k++)
				{
					float w = weight[k] / steep;
					w *= w;
					w *= w;
					weight[k] = w * w;
					total += weight[k];
				}
				float wet = a / (a + catchment * .87f);
				float energy = steep * steep / (steep * steep + .055f);
				float channel = wet * wet * (3 - 2 * wet);
				float shelter = 1 - _grid.River[i];
				float lost = cut * channel * energy * (1 - .37f * _grid.Hardness[i]) * shelter;
				float settle = Mathf.Min(load[i] * .13f * (1 - energy), .065f * cut) * shelter;
				float carry = load[i] + lost * sediment - settle;
				for (int k = 0; k < 8; k++)
				{
					float part = weight[k] / total;
					area[i + _off[k]] += part * a;
					load[i + _off[k]] += part * carry;
				}
				incision[i] = lost;
				deposit[i] = settle;
			}
			var temp = _grid.Change;
			Spread(incision, .94f, work);
			Blur(incision, temp, work);
			Blur(temp, incision, work);
			Smooth(deposit, cut * .3f, work);
			for (int i = 0; i < order.Length; i++)
			{
				work.Step();
				float shelter = 1 - _grid.River[i];
				float worn = Mathf.Min(.19f * cut, Mathf.Max(0, _grid.Height[i] - surface[i]) * .59f);
				_grid.Height[i] += (deposit[i] - Mathf.Max(worn, incision[i])) * shelter;
				float wash = (incision[i] * 1.3f + deposit[i] * 3.7f) / cut;
				_grid.Silt[i] = Mathf.Max(_grid.Silt[i], Mathf.Clamp01(wash));
			}
			Blur(_grid.Silt, temp, work);
			Array.Copy(temp, _grid.Silt, temp.Length);
		}

		private bool IsOutlet(int i)
		{
			int n = _grid.N;
			return i < n || i >= (n - 1) * n || i % n == 0 || i % n == n - 1 || _grid.River[i] > .88f;
		}

		private void Spread(float[] field, float grade, PcgTerrainWork work)
		{
			int n = _grid.N;
			for (int direction = -1; direction <= 1; direction += 2)
			{
				for (int p = n + 1; p < field.Length - n - 1; p++)
				{
					work.Step();
					if (p % n == 0 || p % n == n - 1)
					{
						continue;
					}
					int i = direction < 0 ? p : field.Length - 1 - p;
					int row = i + direction * n;
					float side = field[i + direction] - grade * _grid.Dx;
					float along = field[row] - grade * _grid.Dz;
					float corner = Mathf.Max(field[row - 1], field[row + 1]) - grade * _distance[4];
					field[i] = Mathf.Max(field[i], Mathf.Max(Mathf.Max(side, along), corner));
				}
			}
		}

		public void Resolve(float[] before, float[] water, PcgTerrainWork work)
		{
			var h = _grid.Height;
			var order = _heap ?? Drain(before, work);
			for (int p = order.Length - 1; p >= 0; p--)
			{
				int i = order[p];
				work.Step();
				float level = water[i];
				if (h[i] < before[i] && float.IsFinite(level))
				{
					float available = Mathf.Max(0, before[i] - level);
					h[i] = Mathf.Max(h[i], before[i] - available * .8f);
				}
				if (IsOutlet(i) || h[i] >= before[i])
				{
					continue;
				}
				float floor = before[i];
				for (int k = 0; k < 8; k++)
				{
					int j = i + _off[k];
					if (_level[j] >= _level[i])
					{
						continue;
					}
					float grade = Mathf.Max(0, before[i] - before[j]) * .38f;
					floor = Mathf.Min(floor, h[j] + grade);
				}
				h[i] = Mathf.Max(h[i], floor);
			}
		}

		private void Blur(float[] values, float[] result, PcgTerrainWork work)
		{
			int n = _grid.N;
			for (int i = 0; i < values.Length; i++)
			{
				work.Step();
				if (i >= n && i < n * (n - 1) && i % n > 0 && i % n < n - 1)
				{
					float axis = values[i - n] + values[i + n] + values[i - 1] + values[i + 1];
					float corner = values[i - n - 1] + values[i - n + 1] + values[i + n - 1] + values[i + n + 1];
					result[i] = (8 * values[i] + 2 * axis + corner) * .05f;
				}
				else
				{
					result[i] = values[i];
				}
			}
		}
	}
}

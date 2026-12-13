using System;
using UnityEngine;

namespace PCG.Terrain
{
	internal sealed class Runoff
	{
		private readonly WatershedGrid _grid;
		private readonly int[] _off;
		private readonly float[] _distance;
		private readonly int[] _heap;
		private readonly float[] _level;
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
			_heap = new int[n * n];
			_level = new float[n * n];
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

		private int[] Drain(PcgTerrainWork work)
		{
			int n = _grid.N;
			var order = new int[n * n];
			Array.Fill(_level, float.PositiveInfinity);
			for (int i = 0; i < order.Length; i++)
			{
				work.Step();
				if (i < n || i >= n * (n - 1) || i % n == 0 || i % n == n - 1 || _grid.River[i] > .88f)
				{
					Push(i, _grid.Height[i]);
				}
			}
			int k = 0;
			while (_count > 0)
			{
				work.Step();
				int i = Pop();
				order[k++] = i;
				for (int a = 0; a < 8; a++)
				{
					int j = i + _off[a];
					if ((uint)j >= order.Length || !float.IsPositiveInfinity(_level[j]))
					{
						continue;
					}
					float epsilon = Mathf.Max(.00001f, Mathf.Abs(_level[i]) * .00000025f);
					Push(j, Mathf.Max(_grid.Height[j], _level[i] + epsilon));
				}
			}
			return order;
		}

		public void Apply(float cut, float catchment, float sediment, PcgTerrainWork work)
		{
			int n = _grid.N;
			int[] order = Drain(work);
			var area = new float[order.Length];
			var load = new float[order.Length];
			var weight = new float[8];
			var delta = new float[order.Length];
			float cell = _grid.Dx * _grid.Dz;
			for (int p = order.Length - 1; p >= 0; p--)
			{
				work.Step();
				int i = order[p];
				if (i < n || i >= (n - 1) * n || i % n == 0 || i % n == n - 1 || _grid.River[i] > .88f)
				{
					continue;
				}
				float total = 0;
				float steep = 0;
				for (int k = 0; k < 8; k++)
				{
					float slope = Mathf.Max(0, (_level[i] - _level[i + _off[k]]) / _distance[k]);
					steep = Mathf.Max(steep, slope);
					float f = slope / (1 + slope);
					weight[k] = f * f * f * f;
					total += weight[k];
				}
				if (total <= 0)
				{
					continue;
				}
				float a = area[i] + cell;
				float wet = a / (a + catchment);
				float active = Mathf.Clamp01(steep * 3.4f);
				float channel = wet * wet * (3 - 2 * wet);
				float capacity = cut * channel * active * (1 - .71f * _grid.Hardness[i]);
				float shelter = 1 - _grid.River[i];
				float lost = capacity * shelter;
				float deposit = Mathf.Min(load[i] * (.015f + .52f * (1 - active)), .32f * cut) * shelter;
				delta[i] = deposit - lost;
				float carry = load[i] + lost * sediment - deposit;
				_grid.Silt[i] = Mathf.Max(_grid.Silt[i], Mathf.Clamp01(.67f * channel + deposit / cut));
				for (int k = 0; k < 8; k++)
				{
					float portion = weight[k] / total;
					area[i + _off[k]] += a * portion;
					load[i + _off[k]] += carry * portion;
				}
			}
			var temp = new float[delta.Length];
			Blur(delta, temp, work);
			Blur(temp, delta, work);
			for (int i = 0; i < delta.Length; i++)
			{
				work.Step();
				_grid.Height[i] += delta[i] * (1 - _grid.River[i]);
			}
			Blur(_grid.Silt, temp, work);
			Array.Copy(temp, _grid.Silt, temp.Length);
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

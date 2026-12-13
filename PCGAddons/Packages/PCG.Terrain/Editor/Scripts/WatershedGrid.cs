using System;
using UnityEngine;

namespace PCG.Terrain
{
	public sealed class WatershedGrid
	{
		public readonly int N;
		public readonly Vector3 Origin;
		public readonly float Dx;
		public readonly float Dz;
		public readonly float[] Height;
		public readonly float[] Gravel;
		public readonly float[] Stone;
		public readonly float[] Silt;
		public readonly float[] River;
		public readonly float[] Hardness;
		public readonly float[] Change;

		public WatershedGrid(float[,] heights, Vector3 origin, Vector3 size)
		{
			N = heights.GetLength(0);
			Origin = origin;
			if (N < 2 || heights.GetLength(1) != N || !float.IsFinite(origin.sqrMagnitude + size.sqrMagnitude)
				|| size.x <= 0 || size.y <= 0 || size.z <= 0)
			{
				throw new ArgumentException("Use a square sample grid and a positive terrain size.");
			}
			Dx = size.x / (N - 1);
			Dz = size.z / (N - 1);
			Height = new float[heights.Length];
			Gravel = new float[heights.Length];
			Stone = new float[heights.Length];
			Silt = new float[heights.Length];
			River = new float[heights.Length];
			Hardness = new float[heights.Length];
			Change = new float[heights.Length];
			Buffer.BlockCopy(heights, 0, Height, 0, heights.Length * sizeof(float));
			for (int i = 0; i < Height.Length; i++)
			{
				Height[i] = origin.y + size.y * Height[i];
			}
		}

		public float Slope(int x, int z)
		{
			int i = x + z * N;
			int left = x > 0 ? i - 1 : i;
			int right = x < N - 1 ? i + 1 : i;
			int down = z > 0 ? i - N : i;
			int up = z < N - 1 ? i + N : i;
			float a = (Height[right] - Height[left]) / ((right - left) * Dx);
			float b = (Height[up] - Height[down]) / ((up - down) / N * Dz);
			return Mathf.Sqrt(a * a + b * b);
		}

		public float[] Paint(float[] field, int resolution, PcgTerrainWork work)
		{
			var result = new float[resolution * resolution];
			float scale = (N - 1f) / resolution;
			for (int z = 0; z < resolution; z++)
			{
				float v = (z + .5f) * scale;
				int row = (int)v;
				for (int x = 0; x < resolution; x++)
				{
					work.Step();
					float u = (x + .5f) * scale;
					int i = row * N + (int)u;
					float tx = u - (int)u;
					result[z * resolution + x] = Mathf.Clamp01(Mathf.LerpUnclamped(
						Mathf.LerpUnclamped(field[i], field[i + 1], tx),
						Mathf.LerpUnclamped(field[i + N], field[i + N + 1], tx), v - row));
				}
			}
			return result;
		}
	}
}

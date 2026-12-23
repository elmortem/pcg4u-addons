using System;

namespace PCG.Terrain
{
	public static class TerrainTileCut
	{
		public static int Cells(int samples, int tiles, string name)
		{
			if (tiles < 1 || samples % tiles != 0)
			{
				throw new ArgumentException($"{name} {samples} cannot be divided into {tiles} equal tiles.");
			}
			return samples / tiles;
		}

		public static void CheckResolution(int resolution)
		{
			int cells = resolution - 1;
			if (cells < 32 || cells > 4096 || (cells & cells - 1) != 0)
			{
				throw new ArgumentException($"A tile cannot have {resolution} height samples per side. Use 33, 65, 129, 257, 513, 1025, 2049 or 4097.");
			}
		}

		public static float[,] Heights(float[,] source, int startX, int startZ, int cellsX, int cellsZ, int resolution)
		{
			var result = new float[resolution, resolution];
			int last = resolution - 1;
			for (int z = 0; z < resolution; z++)
			{
				double v = startZ + (double)z * cellsZ / last;
				for (int x = 0; x < resolution; x++)
				{
					double u = startX + (double)x * cellsX / last;
					result[z, x] = Sample(source, u, v);
				}
			}
			return result;
		}

		private static float Sample(float[,] source, double x, double z)
		{
			int column = (int)Math.Floor(x);
			int row = (int)Math.Floor(z);
			float u = (float)(x - column);
			float v = (float)(z - row);
			if (u == 0 && v == 0)
			{
				return source[row, column];
			}
			float a = Line(source, row - 1, column, u);
			float b = Line(source, row, column, u);
			float c = Line(source, row + 1, column, u);
			float d = Line(source, row + 2, column, u);
			return Math.Clamp(Cubic(a, b, c, d, v), 0, 1);
		}

		private static float Line(float[,] source, int row, int column, float u)
		{
			int last = source.GetLength(0) - 1;
			row = Math.Clamp(row, 0, last);
			return Cubic(source[row, Math.Max(0, column - 1)], source[row, Math.Min(last, column)],
				source[row, Math.Min(last, column + 1)], source[row, Math.Min(last, column + 2)], u);
		}

		private static float Cubic(float a, float b, float c, float d, float t)
		{
			return b + 0.5f * t * (c - a + t * (2 * a - 5 * b + 4 * c - d + t * (3 * (b - c) + d - a)));
		}
	}
}

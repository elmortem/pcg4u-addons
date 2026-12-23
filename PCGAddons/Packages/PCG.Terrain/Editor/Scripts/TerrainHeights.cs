using System;
using UnityEngine;

namespace PCG.Terrain
{
	public sealed class TerrainHeights
	{
		private readonly float[,] _data;
		private readonly int _cells;
		private readonly double _x;
		private readonly double _z;
		private readonly float _y;
		private readonly Vector3 _size;

		public TerrainHeights(TerrainData source, Vector3 origin)
			: this(source.GetHeights(0, 0, source.heightmapResolution, source.heightmapResolution), origin, source.size)
		{
		}

		public TerrainHeights(float[,] normalized, Vector3 origin, Vector3 size)
		{
			_data = normalized;
			_cells = normalized.GetLength(0) - 1;
			_x = origin.x;
			_y = origin.y;
			_z = origin.z;
			_size = size;
		}

		public float Height(double x, double z)
		{
			Cell(x, z, out int column, out int row, out float u, out float v);
			float bottom = Mathf.LerpUnclamped(_data[row, column], _data[row, column + 1], u);
			float top = Mathf.LerpUnclamped(_data[row + 1, column], _data[row + 1, column + 1], u);
			return _y + Mathf.LerpUnclamped(bottom, top, v) * _size.y;
		}

		public float Slope(double x, double z)
		{
			double dx = _size.x / _cells;
			double dz = _size.z / _cells;
			double left = Math.Max(_x, x - dx);
			double right = Math.Min(_x + _size.x, x + dx);
			double bottom = Math.Max(_z, z - dz);
			double top = Math.Min(_z + _size.z, z + dz);
			float gx = (Height(right, z) - Height(left, z)) / (float)(right - left);
			float gz = (Height(x, top) - Height(x, bottom)) / (float)(top - bottom);
			return MathF.Atan(MathF.Sqrt(gx * gx + gz * gz)) * Mathf.Rad2Deg;
		}

		private void Cell(double x, double z, out int column, out int row, out float u, out float v)
		{
			double cx = Math.Clamp((x - _x) / _size.x * _cells, 0, _cells);
			double cz = Math.Clamp((z - _z) / _size.z * _cells, 0, _cells);
			column = Math.Min((int)cx, _cells - 1);
			row = Math.Min((int)cz, _cells - 1);
			u = (float)(cx - column);
			v = (float)(cz - row);
		}
	}
}

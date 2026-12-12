using System;
using UnityEngine;

namespace PCG.Terrain
{
	[Serializable]
	public struct PcgTerrainGrid
	{
		public double OriginX, OriginZ;
		public double SpacingX, SpacingZ;
		public int ChunkSize;
		public bool CellCentered;

		public static PcgTerrainGrid Create(double originX, double originZ, double width, double depth,
			int resolution, bool cellCentered)
		{
			int intervals = cellCentered ? resolution : resolution - 1;
			if (resolution <= 0 || intervals <= 0)
			{
				throw new ArgumentOutOfRangeException(nameof(resolution));
			}
			if (!(width > 0 && depth > 0) || !double.IsFinite(width) || !double.IsFinite(depth) ||
				!double.IsFinite(originX) || !double.IsFinite(originZ))
			{
				throw new ArgumentException("Grid origin must be finite and tile dimensions must be positive.");
			}
			return new PcgTerrainGrid
			{
				OriginX = originX, OriginZ = originZ, SpacingX = width / intervals,
				SpacingZ = depth / intervals, CellCentered = cellCentered, ChunkSize = 256
			};
		}

		public double WorldX(int column)
		{
			return OriginX + (column + (CellCentered ? 0.5 : 0)) * SpacingX;
		}

		public double WorldZ(int row)
		{
			return OriginZ + (row + (CellCentered ? 0.5 : 0)) * SpacingZ;
		}

		public Vector2Int Offset(double cornerX, double cornerZ)
		{
			return new Vector2Int(AlignedIndex(cornerX, OriginX, SpacingX), AlignedIndex(cornerZ, OriginZ, SpacingZ));
		}

		public int Chunk(int sample)
		{
			return checked((int)Math.Floor((double)sample / ChunkSize));
		}

		public int LocalIndex(int x, int z)
		{
			int localX = x - Chunk(x) * ChunkSize;
			int localZ = z - Chunk(z) * ChunkSize;
			return localZ * ChunkSize + localX;
		}

		private static int AlignedIndex(double corner, double origin, double spacing)
		{
			double value = (corner - origin) / spacing;
			double index = Math.Round(value);
			if (!double.IsFinite(value) || Math.Abs(value - index) > 1e-4)
			{
				throw new ArgumentException("Tile corner does not align to the terrain grid.");
			}
			return checked((int)index);
		}
	}
}

using UnityEngine;

namespace PCG.Terrain
{
	public sealed class PcgTerrainHeightStackAsset : ScriptableObject
	{
		public TerrainData Source;
		public TerrainData Output;
		public string OutputGuid;
		public string SourceHash;
		public int Resolution;
		public Vector3 Size;
		public int Revision;
		public RectInt Bounds;
		public RectInt Dirty;
		public PcgTerrainHeightStamp Stamp;
		public PcgTerrainHeightChunk[] Chunks;
		public int AlphaResolution;
		public TerrainLayer[] PaintLayers;
		public PcgTerrainMapChunk[] PaintChunks;
		public PcgTerrainMapChunk[] HoleChunks;
		public RectInt PaintBounds;
		public RectInt HoleBounds;
		public int MapRevision;

		public int Columns => (Resolution + PcgTerrainHeightChunk.Side - 1) / PcgTerrainHeightChunk.Side;

		public RectInt ChunkBounds(int index)
		{
			const int side = PcgTerrainHeightChunk.Side;
			int x = index % Columns * side;
			int z = index / Columns * side;
			return new RectInt(x, z, Mathf.Min(side, Resolution - x), Mathf.Min(side, Resolution - z));
		}
	}
}

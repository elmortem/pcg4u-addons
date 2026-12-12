using UnityEngine;

namespace PCG.Terrain
{
	[PreferBinarySerialization]
	public sealed class PcgTerrainMapChunk : ScriptableObject
	{
		public int Index;
		public PcgTerrainChannel Channel;
		public int Revision;
		public byte[] Samples;

		public static int Columns(int resolution)
		{
			const int side = PcgTerrainHeightChunk.Side;
			return (resolution + side - 1) / side;
		}

		public RectInt Bounds(int resolution)
		{
			const int side = PcgTerrainHeightChunk.Side;
			int columns = Columns(resolution);
			int x = Index % columns * side;
			int z = Index / columns * side;
			return new RectInt(x, z, Mathf.Min(side, resolution - x), Mathf.Min(side, resolution - z));
		}
	}
}

using UnityEngine;

namespace PCG.Terrain
{
	[PreferBinarySerialization]
	public sealed class PcgTerrainHeightChunk : ScriptableObject
	{
		public const int Side = 256;
		public int Index;
		public int Revision;
		public ushort[] Levels;
	}
}

using UnityEngine;

namespace PCG.Terrain
{
	public sealed class PcgTerrainHeightStamp : ScriptableObject
	{
		public int Revision;
		public int[] ChunkRevisions;
		public RectInt LastWrite;
		public int MapRevision;
		public int[] PaintRevisions;
		public int[] HoleRevisions;
	}
}

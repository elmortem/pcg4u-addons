using UnityEngine;

namespace PCG.Terrain.Spike
{
	[PreferBinarySerialization]
	public sealed class TerrainSpikeChunk : ScriptableObject
	{
		public int Version;
		public float[] Heights;
	}
}

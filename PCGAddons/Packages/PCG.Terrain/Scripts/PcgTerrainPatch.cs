using PCG.GraphModel;
using UnityEngine;

namespace PCG.Terrain
{
	public sealed class PcgTerrainPatch : IPcgContentHash
	{
		public readonly TerrainData Source;
		public readonly Vector3 Origin;
		public readonly TerrainLayer Paint;
		public readonly PcgTerrainLayerPayload Payload;
		private readonly int _sourceHash;

		public PcgTerrainPatch(TerrainData source, Vector3 origin, TerrainLayer paint, PcgTerrainLayerPayload payload, int sourceHash)
		{
			Source = source;
			Origin = origin;
			Paint = paint;
			Payload = payload;
			_sourceHash = sourceHash;
		}

		public int GetContentHash()
		{
			return unchecked((_sourceHash * 397 ^ Origin.GetHashCode()) * 397 ^ Payload.PayloadHash);
		}
	}
}

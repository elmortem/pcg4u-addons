using System;
using PCG.GraphModel;
using UnityEngine;

namespace PCG.Terrain
{
	public sealed class PcgTerrainTile : IPcgContentHash
	{
		public readonly TerrainData Source;
		public readonly TerrainData Output;
		public readonly TerrainData Surface;
		public readonly Vector3 Origin;
		public readonly RectInt Heights;
		public readonly RectInt Splat;
		public readonly RectInt Holes;
		private readonly int _version;
		private readonly Func<bool> _current;

		internal PcgTerrainTile(TerrainData source, TerrainData output, TerrainData surface, Vector3 origin,
			RectInt heights, RectInt splat, RectInt holes, int version, Func<bool> current)
		{
			Source = source;
			Output = output;
			Surface = surface;
			Origin = origin;
			Heights = heights;
			Splat = splat;
			Holes = holes;
			_version = version;
			_current = current;
		}

		internal bool IsCurrent => _current();

		public int GetContentHash()
		{
			return unchecked(_version * 397 ^ Origin.GetHashCode());
		}
	}
}

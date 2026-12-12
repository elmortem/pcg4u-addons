using System.Collections.Generic;
using PCG.Terrains;
using UnityEditor;
using UnityEngine;

namespace PCG.Terrain
{
	internal static class TerrainInput
	{
		public static int Version(TerrainData terrain, TerrainLayer paint)
		{
			if (terrain == null)
			{
				return 0;
			}
			int hash = Key(terrain, PcgTerrainContentVersion.Get(terrain));
			foreach (var layer in terrain.terrainLayers)
			{
				if (layer != null)
				{
					hash = unchecked(hash * 397 ^ Key(layer, PcgTerrainContentVersion.Get(layer)));
				}
			}
			if (paint != null)
			{
				hash = unchecked(hash * 397 ^ Key(paint, PcgTerrainContentVersion.Get(paint)));
			}
			return hash;
		}

		private static int Key(Object asset, int version)
		{
			if (AssetDatabase.TryGetGUIDAndLocalFileIdentifier(asset, out string guid, out long local))
			{
				foreach (char c in guid)
				{
					version = unchecked(version * 397 ^ c);
				}
				version = unchecked(version * 397 ^ local.GetHashCode());
			}
			return version;
		}

		public static void Collect(TerrainData terrain, TerrainLayer paint, List<Object> result)
		{
			if (terrain != null)
			{
				result.Add(terrain);
				foreach (var layer in terrain.terrainLayers)
				{
					if (layer != null)
					{
						result.Add(layer);
					}
				}
			}
			if (paint != null)
			{
				result.Add(paint);
			}
		}
	}
}

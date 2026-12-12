using System;
using System.Collections.Generic;
using PCG.Utilities;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PCG.Terrain
{
	internal static class TerrainProxyLifetime
	{
		private static readonly Dictionary<TerrainData, WeakReference<TerrainStackSourceNodeExecutor>> Entries = new();

		static TerrainProxyLifetime()
		{
			AssemblyReloadEvents.beforeAssemblyReload += Clear;
			EditorApplication.quitting += Clear;
			EditorApplication.projectChanged += Sweep;
		}

		public static void Track(TerrainStackSourceNodeExecutor owner, TerrainData terrain)
		{
			Sweep();
			Entries.Add(terrain, new WeakReference<TerrainStackSourceNodeExecutor>(owner));
		}

		public static void Release(TerrainData terrain)
		{
			Entries.Remove(terrain);
			if (terrain != null)
			{
				GeometryCache.InvalidateTerrain(terrain);
				Object.DestroyImmediate(terrain);
			}
		}

		private static void Sweep()
		{
			var expired = new List<TerrainData>();
			foreach (var entry in Entries)
			{
				if (!entry.Value.TryGetTarget(out _))
				{
					expired.Add(entry.Key);
				}
			}
			foreach (var terrain in expired)
			{
				Release(terrain);
			}
		}

		private static void Clear()
		{
			foreach (var terrain in new List<TerrainData>(Entries.Keys))
			{
				Release(terrain);
			}
		}
	}
}

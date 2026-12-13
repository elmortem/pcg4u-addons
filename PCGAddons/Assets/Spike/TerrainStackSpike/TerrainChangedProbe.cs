#if UNITY_EDITOR
using System;
using UnityEngine;

namespace PCG.Terrain.Spike
{
	[ExecuteAlways]
	public sealed class TerrainChangedProbe : MonoBehaviour
	{
		public Action<TerrainChangedFlags> Changed;

		private void OnTerrainChanged(TerrainChangedFlags flags)
		{
			if (Changed != null)
			{
				Changed(flags);
			}
		}
	}
}
#endif

using System;
using PCG.GraphModel;
using UnityEngine;

namespace PCG.Terrain
{
	[Serializable]
	public abstract class TerrainLayerNode : PcgPreviewNode
	{
		[PcgMemberInfo("Include this layer in the composite.")]
		public bool Enabled = true;

		[Input(Connection = PcgConnectionType.Override, Backing = PcgShowBackingValue.Never)]
		[PcgMemberInfo("Connect Tile from an earlier stage to use its surface and world origin in place of Terrain and Offset.")]
		public PcgTerrainTile PreviousTile;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Terrain data that defines the sample grid.")]
		public TerrainData Terrain;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("World position of the lower terrain corner.")]
		public Vector3 Offset;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Apply smaller stage numbers first.")]
		public int Stage;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Apply smaller priorities first within the stage. The node address resolves ties.")]
		public int Priority;

		[Output]
		[PcgMemberInfo("Connect this patch to Layers on Terrain Stack Source.")]
		public PcgTerrainPatch Layer => default;
	}
}

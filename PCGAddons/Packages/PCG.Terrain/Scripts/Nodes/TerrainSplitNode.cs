using System;
using PCG.GraphModel;
using PCG.Terrains;
using UnityEngine;

namespace PCG.Terrain
{
	[Serializable]
	[PcgNodeInfo("Cut one terrain into a grid of tiles with matching edges.",
		DisplayName = "Terrain Split", Category = "Terrain", Tags = new[] { "terrain", "tiles", "split", "bake", "world" })]
	public sealed class TerrainSplitNode : PcgPreviewNode
	{
		[Input(Connection = PcgConnectionType.Override, Backing = PcgShowBackingValue.Never)]
		[PcgMemberInfo("Connect Tile from the last terrain stage to use its surface and world origin in place of Terrain and Offset.")]
		public PcgTerrainTile PreviousTile;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Terrain data to cut.")]
		public TerrainData Terrain;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("World position of the lower terrain corner.")]
		public Vector3 Offset;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Number of tiles along X.")]
		public int Columns = 4;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Number of tiles along Z.")]
		public int Rows = 4;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Height samples per tile side, such as 257 or 513. Zero keeps the source spacing.")]
		public int HeightResolution;

		[Output]
		[PcgMemberInfo("Tiles row by row. Each element has Int attributes tile, tileX and tileZ. Connect to Terrain Sources on Bake Assets.")]
		public PcgTerrainSource Tiles => default;

		[Output]
		[PcgMemberInfo("Number of tiles.")]
		public int Count => default;
	}
}

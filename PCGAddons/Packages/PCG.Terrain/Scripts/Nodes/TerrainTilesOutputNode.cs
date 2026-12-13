using System;
using PCG.GraphModel;

namespace PCG.Terrain
{
	[Serializable]
	[PcgNodeInfo("Apply heights, material weights and holes to separate terrain outputs in one reversible operation.",
		DisplayName = "Terrain Tiles Output", Category = "Terrain", Tags = new[] { "tiles", "layers", "seams" })]
	public sealed class TerrainTilesOutputNode : PcgPreviewNode
	{
		[Input(Backing = PcgShowBackingValue.Never, MultipleEdges = true)]
		[PcgMemberInfo("Connect the Tile outputs of Terrain Stack Source nodes on the same world grid.")]
		public PcgTerrainTile Tiles;

		[Output]
		[PcgMemberInfo("Number of prepared terrain tiles. Use Apply Tiles to change output assets.")]
		public int Count => default;
	}
}

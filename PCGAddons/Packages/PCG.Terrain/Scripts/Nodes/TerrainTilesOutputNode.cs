using System;
using PCG.GraphModel;
using PCG.Instances;
using System.Collections.Generic;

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

		[PcgMemberInfo("For a single tile, assign the separate terrain output here and leave Height Output on the stack empty. Writing the result then keeps placement caches valid. For multiple tiles use each stack's Height Output.")]
		public UnityEngine.TerrainData SingleOutput;

		[Output]
		[PcgMemberInfo("Number of prepared terrain tiles. Use Apply Tiles to change output assets.")]
		public int Count => default;

		[Output]
		[PcgMemberInfo("Optional. Connect directly to Result to apply the tiles during generation. Clear keeps the saved terrain. Use Undo to restore it.")]
		public List<InstanceData> ApplyOnGenerate => default;
	}
}

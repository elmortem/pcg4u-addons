using System;
using PCG.GraphModel;
using UnityEngine;

namespace PCG.Terrain
{
	[Serializable]
	[PcgNodeInfo("Read height, paint and hole layers as a temporary terrain. Keep the source unchanged.",
		DisplayName = "Terrain Stack Source", Category = "Terrain", Tags = new[] { "terrain", "composite", "layers" })]
	public sealed class TerrainStackSourceNode : PcgPreviewNode
	{
		[Input(Connection = PcgConnectionType.Override, Backing = PcgShowBackingValue.Never)]
		[PcgMemberInfo("Continue from Tile on an earlier stage. Inherit its surface, world origin, source and output. Use the same Tile on the incoming layers.")]
		public PcgTerrainTile PreviousTile;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Base terrain data. The node reads this asset and writes to a separate terrain.")]
		public TerrainData Terrain;

		[PcgMemberInfo("Create a separate copy with Assets > Create > PCG > Terrain Height Output. Leave empty to inherit the output from Previous Tile. Connect Tile to Terrain Tiles Output for all channels.")]
		public TerrainData HeightOutput;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Use the same world origin as the layer inputs.")]
		public Vector3 TerrainOffset;

		[Input(Backing = PcgShowBackingValue.Never, MultipleEdges = true)]
		[PcgMemberInfo("Patches on this terrain. Order depends on stage, priority and node address.")]
		public PcgTerrainPatch Layers;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Exclude this stage and all later stages. Disable Limit Stage to include every stage.")]
		public int BeforeStage = 1;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Read only stages before Before Stage.")]
		public bool LimitStage;

		[Output]
		[PcgMemberInfo("Temporary height, paint and hole data. Connect to terrain readers.")]
		public TerrainData Surface => default;

		[Output]
		[PcgMemberInfo("World origin of the temporary terrain.")]
		public Vector3 Offset => default;

		[Output]
		[PcgMemberInfo("Prepared surface, output asset and world origin for Terrain Tiles Output.")]
		public PcgTerrainTile Tile => default;
	}
}

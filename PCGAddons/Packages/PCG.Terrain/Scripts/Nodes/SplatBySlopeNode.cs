using System;
using PCG.GraphModel;
using UnityEngine;

namespace PCG.Terrain
{
	[Serializable]
	[PcgNodeInfo("Paint a terrain layer according to height gradients.",
		DisplayName = "Splat By Slope", Category = "Terrain", Tags = new[] { "terrain", "splat", "layer" })]
	public sealed class SplatBySlopeNode : TerrainLayerNode
	{

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Slope interval in degrees from horizontal.")]
		public Vector2 Degrees = new(30, 90);

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Blend distance outside the interval in degrees.")]
		public float Feather = 5;
		[NodeEnum]
		[PcgMemberInfo("Blend a target channel, increase its weight or keep the larger weight.")]
		public PcgTerrainSplatMode SplatMode;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Select a saved terrain layer. The composite can add it to its channel list.")]
		public TerrainLayer Paint;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Layer strength from zero to one.")]
		public float Opacity = 1;
	}
}

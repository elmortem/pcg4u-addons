using System;
using PCG.GraphModel;
using UnityEngine;

namespace PCG.Terrain
{
	[Serializable]
	[PcgNodeInfo("Paint a terrain layer in a variable-width corridor.",
		DisplayName = "Splat By Spline", Category = "Terrain", Tags = new[] { "terrain", "splat", "layer" })]
	public sealed class SplatBySplineNode : TerrainLayerNode
	{
		[Input(Backing = PcgShowBackingValue.Never)]
		[PcgMemberInfo("Apply the patch along each spline in world coordinates.")]
		public global::PCG.Splines.PcgSplineSet Splines;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Full width in meters when the spline has no width channel.")]
		public float Width = 6;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Use the pcg.width channel where available.")]
		public bool UseWidthChannel = true;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Samples per curve, including the endpoints.")]
		public int Segments = 32;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Distance in meters over which the brush fades to zero.")]
		public float Falloff = 2;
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

using System;
using PCG.GraphModel;
using UnityEngine;

namespace PCG.Terrain
{
	[Serializable]
	[PcgNodeInfo("Paint circular terrain patches at point positions.",
		DisplayName = "Splat Around Points", Category = "Terrain", Tags = new[] { "terrain", "splat", "layer" })]
	public sealed class SplatAroundPointsNode : TerrainLayerNode
	{
		[Input(Backing = PcgShowBackingValue.Never)]
		[PcgMemberInfo("Use each point as a brush center. Point scale multiplies Radius.")]
		public global::PCG.Points.PcgPointCloud Points;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Use this world position when Points is not connected.")]
		public Vector3 Center;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Brush radius in meters.")]
		public float Radius = 5;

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

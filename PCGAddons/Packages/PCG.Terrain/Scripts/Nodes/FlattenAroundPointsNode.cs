using System;
using PCG.GraphModel;
using UnityEngine;

namespace PCG.Terrain
{
	[Serializable]
	[PcgNodeInfo("Shape terrain at point positions with circular falloff.",
		DisplayName = "Flatten Around Points", Category = "Terrain", Tags = new[] { "terrain", "flatten", "layer" })]
	public sealed class FlattenAroundPointsNode : TerrainGradingNode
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
		[PcgMemberInfo("Check for water within this distance of the site edge in meters.")]
		public float FloodDistance = 40;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Keep the absolute site target this many meters above nearby water. Add uses relative heights.")]
		public float Freeboard = 1.5f;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Distance in meters over which the brush fades to zero.")]
		public float Falloff = 2;
		[NodeEnum]
		[PcgMemberInfo("Alpha sets the target. Add applies a relative height. Min cuts and Max fills.")]
		public PcgTerrainHeightMode HeightMode;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Vertical offset in meters. Add mode applies this value as a delta.")]
		public float HeightOffset;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Layer strength from zero to one.")]
		public float Opacity = 1;
	}
}

using System;
using PCG.GraphModel;
using UnityEngine;

namespace PCG.Terrain
{
	[Serializable]
	[PcgNodeInfo("Cut or fill circular terrain holes.",
		DisplayName = "Holes Around Points", Category = "Terrain", Tags = new[] { "terrain", "holes", "layer" })]
	public sealed class HolesAroundPointsNode : TerrainLayerNode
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
		[NodeEnum]
		[PcgMemberInfo("Cut the terrain surface or fill existing holes.")]
		public PcgTerrainHoleMode HoleMode;
	}
}

using System;
using System.Collections.Generic;
using PCG.GraphModel;
using PCG.Points;

namespace PCG.Geometry
{
	[Serializable]
	[PcgNodeInfo("Scatter points on the highest triangles of a mesh or at absolute heights. Apply spacing in rule order.",
		DisplayName = "Surface Scatter", Category = "Geometry", Tags = new[] { "geometry", "scatter", "points", "surface" })]
	public sealed class SurfaceScatterNode : PcgPreviewNode
	{
		[Input(Connection = PcgConnectionType.Override, Backing = PcgShowBackingValue.Never)]
		[PcgMemberInfo("Target mesh for vertical projection. Absolute rules work without a mesh.")]
		public GeometryMesh Source;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Seed for point positions, scale and yaw.")]
		public int Seed = 1;

		[PcgMemberInfo("Ordered rules. Size specifies full X and Z extents in meters. Earlier accepted points reserve space.")]
		public List<SurfaceScatterRule> Rules = new();

		[Output]
		[PcgMemberInfo("Upright points with integer model and float yaw attributes.")]
		public PcgPointCloud Results => default;
	}
}

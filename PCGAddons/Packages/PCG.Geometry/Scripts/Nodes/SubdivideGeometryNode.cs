using System;
using PCG.GraphModel;

namespace PCG.Geometry
{
	[Serializable]
	[PcgNodeInfo("Split each triangle into four and interpolate UVs at edge midpoints.",
		DisplayName = "Subdivide Geometry",
		Category = "Geometry",
		Tags = new[] { "geometry", "subdivide", "mesh" })]
	public sealed class SubdivideGeometryNode : PcgPreviewNode
	{
		[Input(Backing = PcgShowBackingValue.Never, Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Input mesh data.")]
		public GeometryMesh Source;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Number of subdivision passes. Each pass multiplies the triangle count by four.")]
		public int Levels = 1;

		[Output]
		[PcgMemberInfo("Resulting mesh data.")]
		public GeometryMesh Geometry => default;
	}
}

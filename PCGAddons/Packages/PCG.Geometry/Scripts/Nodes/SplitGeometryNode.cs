using System;
using PCG.GraphModel;
using UnityEngine;

namespace PCG.Geometry
{
	[Serializable]
	[PcgNodeInfo("Cut triangles along a plane. Keep each side as a separate open mesh.",
		DisplayName = "Split Geometry",
		Category = "Geometry",
		Tags = new[] { "geometry", "split", "cut", "plane", "slice" })]
	public sealed class SplitGeometryNode : PcgPreviewNode
	{
		[Input(Backing = PcgShowBackingValue.Never, Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Connect the mesh to cut.")]
		public GeometryMesh Source;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Set a point on the cutting plane.")]
		public Vector3 Origin;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Point towards the positive side of the plane.")]
		public Vector3 Normal = Vector3.right;

		[Output]
		[PcgMemberInfo("Positive side and faces that lie on the plane.")]
		public GeometryMesh Geometry => default;

		[Output]
		[PcgMemberInfo("Negative side. Both outputs interpolate UVs and copy face attributes.")]
		public GeometryMesh Remainder => default;
	}
}

using System;
using PCG.GraphModel;

namespace PCG.Geometry
{
	[Serializable]
	[PcgNodeInfo("Combine input meshes in connection order. Keep face attributes and UV seams.",
		DisplayName = "Merge Geometry",
		Category = "Geometry",
		Tags = new[] { "geometry", "merge", "geometry" })]
	public sealed class MergeGeometryNode : PcgPreviewNode
	{
		[Input(Backing = PcgShowBackingValue.Never)]
		[PcgMemberInfo("Connect the meshes to combine. This operation keeps overlapping surfaces.")]
		public GeometryMesh Sources;

		[Output]
		[PcgMemberInfo("Combined mesh data.")]
		public GeometryMesh Geometry => default;
	}
}

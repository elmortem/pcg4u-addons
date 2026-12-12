using System;
using PCG.GraphModel;

namespace PCG.Geometry
{
	[Serializable]
	[PcgNodeInfo("Assign one surface category to every triangle before merging parts. Select the material in Geometry Output.",
		DisplayName = "Set Geometry Surface",
		Category = "Geometry",
		Tags = new[] { "geometry", "surface", "material" })]
	public sealed class SetGeometrySurfaceNode : PcgPreviewNode
	{
		[Input(Backing = PcgShowBackingValue.Never, Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Connect the mesh or merged parts that need one material slot.")]
		public GeometryMesh Source;

		[NodeEnum]
		[PcgMemberInfo("Set the surface category for all input triangles. Side uses the base material.")]
		public GeometrySurface Surface;

		[Output]
		[PcgMemberInfo("A separate mesh with the selected surface, original UVs and all other face attributes.")]
		public GeometryMesh Geometry => default;
	}
}

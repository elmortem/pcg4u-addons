using System;
using PCG.GraphModel;
using PCG.Sweep;

namespace PCG.Geometry
{
	[Serializable]
	[PcgNodeInfo("Subtract closed outlines before extrusion. Keep both parts as independent meshes.",
		DisplayName = "Cut Profile",
		Category = "Geometry",
		Tags = new[] { "geometry", "boolean", "opening", "profile", "difference" })]
	public sealed class CutProfileNode : PcgPreviewNode
	{
		[Input(Backing = PcgShowBackingValue.Never, Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Connect the closed outline to cut.")]
		public SweepProfile Profile;

		[Input(Backing = PcgShowBackingValue.Never, MultipleEdges = true)]
		[PcgMemberInfo("Connect one or more closed outlines. Overlapping cutters act together.")]
		public SweepProfile Cutters;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Set the thickness along Z. Zero gives a flat XY sheet facing positive Z.")]
		public float Depth = 0.2f;

		[Output]
		[PcgMemberInfo("Extruded profile outside the cutters.")]
		public GeometryMesh Geometry => default;

		[Output]
		[PcgMemberInfo("Extruded part inside the cutters.")]
		public GeometryMesh Removed => default;
	}
}

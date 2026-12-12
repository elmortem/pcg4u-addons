using System;
using PCG.GraphModel;
using PCG.Points;

namespace PCG.Geometry
{
	[Serializable]
	[PcgNodeInfo("Partition planar faces and generate inset panels and attachment points.",
		DisplayName = "Panelize Geometry",
		Category = "Geometry",
		Tags = new[] { "geometry", "panelize", "mesh" })]
	public sealed class PanelizeGeometryNode : PcgPreviewNode
	{
		[Input(Backing = PcgShowBackingValue.Never, Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Input mesh data.")]
		public GeometryMesh Source;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Seed for split positions and panel height variation.")]
		public int Seed = 1;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Target panel area in square units before the gap.")]
		public float TargetArea = 0.25f;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Maximum number of recursive splits. Use zero for one panel per patch.")]
		public int MaxDepth = 6;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Distance between adjacent panel bases.")]
		public float Gap = 0.02f;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Height above the source face.")]
		public float Height = 0.03f;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Relative height variation from 0 to 1.")]
		public float Variation = 0.15f;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Shrink each raised top by this fraction relative to the panel base.")]
		public float Taper = 0.02f;

		[Output]
		[PcgMemberInfo("Point at each panel top with normal, panelId, panelArea and sourceFace.")]
		public PcgPointCloud Centers => default;

		[Output]
		[PcgMemberInfo("Raised panel surfaces only. Merge them with the source to retain the base.")]
		public GeometryMesh Geometry => default;
	}
}

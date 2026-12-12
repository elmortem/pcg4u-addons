using System;
using PCG.GraphModel;
using PCG.Points;
using PCG.Polygons;
using PCG.Geometry;

namespace PCG.Grammar
{
	[Serializable]
	[PcgNodeInfo("Sweep the straight skeleton of a region into pitched surfaces and oriented attachment points.",
		DisplayName = "Roof Mesh", Category = "Grammar", Tags = new[] { "geometry", "skeleton", "hip", "gable", "slope" })]
	public sealed class RoofMeshNode : PcgPreviewNode
	{
		[Input(Backing = PcgShowBackingValue.Never)]
		[PcgMemberInfo("Closed regions on the XZ plane. Holes move out as the outer ring moves in.")]
		public RegionSet Regions;

		[NodeEnum]
		[PcgMemberInfo("Use equal slopes, a gable along the long axis of a rectangle, or fixed edges selected by attribute.")]
		public GrammarRoofMode Mode;

		[PcgMemberInfo("Boolean edge column for Gable Edges mode. Fixed edges must not meet each other.")]
		public string GableAttribute = "gable";

		[Input]
		[PcgMemberInfo("Eave height above the plane of each region.")]
		public float Height;

		[Input]
		[PcgMemberInfo("Slope in degrees, greater than 0 and less than 90.")]
		public float Slope = 35;

		[Input]
		[PcgMemberInfo("Horizontal overhang in meters. Use zero with edge attributes.")]
		public float Overhang;

		[Input]
		[PcgMemberInfo("Vertical thickness in meters. Set zero for an open surface.")]
		public float Thickness;

		[Input]
		[PcgMemberInfo("UV repetitions per meter on the slope.")]
		public float UvScale = 1;

		[Input]
		[PcgMemberInfo("Fill vertical gable ends.")]
		public bool CloseGables;

		[Output]
		[PcgMemberInfo("Triangle data with surface, regionIndex and edgeIndex. Connect to Geometry Output.")]
		public GeometryMesh Geometry => default;

		[Output]
		[PcgMemberInfo("Horizontal ridge segments. Use local X for length.")]
		public PcgPointCloud Ridges => default;

		[Output]
		[PcgMemberInfo("Boundary segments at eave height.")]
		public PcgPointCloud Eaves => default;

		[Output]
		[PcgMemberInfo("Inclined joins. Use arcRole for hips (2), valleys (3) or gable edges (4).")]
		public PcgPointCloud Joins => default;

		[Output]
		[PcgMemberInfo("Centers of the slope patches. Local Y follows the surface normal.")]
		public PcgPointCloud Slots => default;
	}
}

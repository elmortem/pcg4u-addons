using System;
using PCG.GraphModel;
using PCG.Points;
using PCG.Polygons;

namespace PCG.Grammar
{
	[Serializable]
	[PcgNodeInfo("Read oriented edges and reserve one slot at each corner of a region.",
		DisplayName = "Region Edges To Segments", Category = "Grammar", Tags = new[] { "grammar", "contour", "edges", "corners" })]
	public sealed class RegionEdgesToSegmentsNode : PcgPreviewNode
	{
		[Input(Backing = PcgShowBackingValue.Never)]
		[PcgMemberInfo("Input contours on the XZ plane. The region and edge attributes pass to the results.")]
		public RegionSet Regions;

		[Input]
		[PcgMemberInfo("Include the edges of inner rings.")]
		public bool IncludeHoles = true;

		[Input]
		[PcgMemberInfo("Center height above the region plane.")]
		public float Offset;

		[Input]
		[PcgMemberInfo("Full height of each segment.")]
		public float Height = 1;

		[Input]
		[PcgMemberInfo("Full depth of each segment.")]
		public float Depth = 0.2f;

		[Input]
		[PcgMemberInfo("Reserve this length on each side of a corner. Set zero for continuous edges.")]
		public float CornerClearance;

		[Input]
		[PcgMemberInfo("Increase clearance to prevent overlaps on angled joins. Uses half the depth and the local turn.")]
		public bool Miter;

		[Output]
		[PcgMemberInfo("One oriented point per usable edge. Use local X as the length axis.")]
		public PcgPointCloud Results => default;

		[Output]
		[PcgMemberInfo("One slot per vertex. Its X axis bisects the incoming and outgoing tangents.")]
		public PcgPointCloud Corners => default;

		[Output]
		[PcgMemberInfo("Original edges that cannot fit both end reservations.")]
		public PcgPointCloud Incomplete => default;
	}
}

using System;
using PCG.GraphModel;
using PCG.Splines;
using PCG.Points;

namespace PCG.Grammar
{
	[Serializable]
	[PcgNodeInfo("Converts pairs of adjacent spline knots to oriented point bounds and adjacency attributes.", DisplayName = "Spline To Segment",
		Category = "Grammar", Tags = new[] { "grammar", "modules", "splines" })]
	public sealed class SplineToSegmentNode : PcgPreviewNode
	{
		[Input]
		[PcgMemberInfo("Input splines. Each spline is processed independently.", Tags = new[] { "grammar", "splines" })]
		public PcgSplineSet Splines = new();

		[Input]
		[PcgMemberInfo("Height of the segment bounds.", Tags = new[] { "grammar", "height" })]
		public float Height = 1f;

		[Input]
		[PcgMemberInfo("Depth of the segment bounds.", Tags = new[] { "grammar", "depth" })]
		public float Depth = 1f;

		[Output]
		[PcgMemberInfo("Segment centers. Local X follows the chord between knots.", Tags = new[] { "grammar", "results" })]
		public PcgPointCloud Results => default;
	}
}

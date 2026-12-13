using System;
using PCG.Attributes;
using PCG.GraphModel;
using PCG.Points;
using UnityEngine;

namespace PCG.Splines
{
	[Serializable]
	[PcgNodeInfo("Samples spline paths at fixed distances and exact interval boundaries with time and section frames.",
		DisplayName = "Mark Path Intervals",
		Category = "Splines",
		Tags = new[] { "spline", "path", "interval", "time", "growth" })]
	public sealed class MarkPathIntervalsNode : PcgPreviewNode
	{
		[Input]
		[PcgMemberInfo("One or more sets of paths. Each spline gives one sample cloud.")]
		public PcgSplineSet Splines = new();

		[Input]
		[PcgMemberInfo("String column with a unique, nonempty name for each path. Required for multiple paths.")]
		public string PathKey = "";

		[Input]
		[PcgMemberInfo("Name of a single path when Path Key is empty.")]
		public string PathName = "path";

		[Input]
		[PcgMemberInfo("Distance in metres between regular samples. The node adds samples at interval boundaries.")]
		public float Step = 1;

		[Input]
		[PcgMemberInfo("Travel time in seconds from the first knot to the end of the path.")]
		public float Duration = 1;

		[Input]
		[PcgMemberInfo("Time in seconds at the first knot.")]
		public float Delay;

		[Input]
		[PcgMemberInfo("Normalized time at a given fraction of arc length. Use a nondecreasing curve from (0, 0) to (1, 1).")]
		public AnimationCurve Progress = AnimationCurve.Linear(0, 0, 1, 1);

		[Input]
		[PcgMemberInfo("Positive section width in metres for paths without a pcg.width channel.")]
		public float DefaultWidth = 1;

		[Input]
		[PcgMemberInfo("Optional table with path (String), segment (Int), begin and end (Float) covering [0, 1] per path.")]
		public PcgAttributeSet Intervals;

		[Output]
		[PcgMemberInfo("One cloud per path with spline attributes, path, segment, arc01, timeSeconds, tangent, up and section scale.")]
		public PcgPointCloud Samples => default;

		[Output]
		[PcgMemberInfo("Intervals in path order with begin and end arc fractions and beginTime and endTime in seconds.")]
		public PcgAttributeSet Segments => default;

		[Output]
		[PcgMemberInfo("Start of each segment and the final endpoint of each open path. The boundary belongs to the next segment.")]
		public PcgPointCloud Markers => default;
	}
}

using PCG.Attributes;
using PCG.GraphModel;

namespace PCG.Splines
{
	[System.Serializable]
	[PcgNodeInfo("Writes an absolute world-space width channel onto splines.",
		DisplayName = "Spline Width",
		Category = "Splines",
		Tags = new[] { "spline", "width", "road", "channel" })]
	public sealed class SplineWidthNode : PcgPreviewNode
	{
		[Input]
		[PcgMemberInfo("Splines that receive the width channel.", Tags = new[] { "spline", "source" })]
		public PcgSplineSet Splines = new();

		[Input]
		[PcgMemberInfo("Absolute profile width in world units.", Tags = new[] { "width", "world" })]
		public float Width = 4f;

		[NodeEnum]
		[PcgMemberInfo("Set a constant width, read a spline attribute or look up one table row per spline.")]
		public SplineWidthMode Mode;

		[Input]
		[PcgMemberInfo("Table of unique keys and numeric widths for Table mode.")]
		public PcgAttributeSet Table;

		[Input]
		[PcgMemberInfo("Spline attribute to match against Key in Table mode.")]
		public string Selector = "roadClass";

		[Input]
		[PcgMemberInfo("Unique table column with the same type as Selector.")]
		public string Key = "roadClass";

		[Input]
		[PcgMemberInfo("Positive Float or Int width column in the source spline set or table.")]
		public string WidthColumn = "width";

		[NodeEnum]
		[PcgMemberInfo("Fail on a missing key or use Width and list a copy in Unmatched.")]
		public SplineMissingWidth Missing;

		[Output]
		[PcgMemberInfo("Copied splines carrying the width channel.", Tags = new[] { "spline", "width", "results" })]
		public PcgSplineSet Results => default;

		[Output]
		[PcgMemberInfo("Splines whose table keys were missing. Each copy carries the fallback width.")]
		public PcgSplineSet Unmatched => default;
	}
}

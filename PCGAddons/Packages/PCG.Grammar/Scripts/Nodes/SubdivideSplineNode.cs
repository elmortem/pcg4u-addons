using System;
using PCG.GraphModel;
using PCG.Splines;
using System.Collections.Generic;
using PCG.Instances;
using PCG.Points;

namespace PCG.Grammar
{
	[Serializable]
	[PcgNodeInfo("Places straight modules with both endpoints on the curve. Restarts the pattern at sharp corners.", DisplayName = "Subdivide Spline",
		Category = "Grammar", Tags = new[] { "grammar", "modules", "splines" })]
	public sealed class SubdivideSplineNode : GrammarFitNode
	{
		[Input]
		[PcgMemberInfo("Input splines. Each spline is processed independently.", Tags = new[] { "grammar", "splines" })]
		public PcgSplineSet Splines = new();

		[Input]
		[PcgMemberInfo("Maximum distance error when fitting chords to the curve.", Tags = new[] { "grammar", "placementtolerance" })]
		public float PlacementTolerance = 0.001f;

		[Input]
		[PcgMemberInfo("Restart the pattern at knots with a larger turn angle in degrees. Use 180 to disable.", Tags = new[] { "grammar", "cornerangle" })]
		public float CornerAngle = 45f;

		[Output]
		[PcgMemberInfo("Module points, arc distances and indices of source splines.", Tags = new[] { "grammar", "results" })]
		public PcgPointCloud Results => default;

		[Output]
		[PcgMemberInfo("Original splines with unfilled sections.", Tags = new[] { "grammar", "incomplete" })]
		public PcgSplineSet Incomplete => default;

		[Output]
		[PcgMemberInfo("Optional prefab rules. Use the symbol selector in Game Objects By Attribute.", Tags = new[] { "grammar", "rules" })]
		public List<AttributeRuleEntry> Rules => default;
	}
}

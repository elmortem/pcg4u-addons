using System;
using PCG.GraphModel;
using PCG.Splines;
using UnityEngine;

namespace PCG.Grammar
{
	[Serializable]
	[PcgNodeInfo("Copies spline sections along a vector. Each copy carries the size and symbol of its module.", DisplayName = "Duplicate Cross-Sections",
		Category = "Grammar", Tags = new[] { "grammar", "modules", "splines" })]
	public sealed class DuplicateCrossSectionsNode : GrammarFitNode
	{
		[Input]
		[PcgMemberInfo("Input splines. Each spline is processed independently.", Tags = new[] { "grammar", "splines" })]
		public PcgSplineSet Splines = new();

		[Input]
		[PcgMemberInfo("Vector from the base of the first section to the end of the stack.", Tags = new[] { "grammar", "extrudevector" })]
		public Vector3 ExtrudeVector = new Vector3(0f, 3f, 0f);

		[PcgMemberInfo("Optional float3 source attribute that overrides the extrusion vector.", Tags = new[] { "grammar", "vectorattribute" })]
		public string VectorAttribute;

		[Output]
		[PcgMemberInfo("One translated spline at the base of each section.", Tags = new[] { "grammar", "results" })]
		public PcgSplineSet Results => default;

		[Output]
		[PcgMemberInfo("Input splines whose stack did not fit.", Tags = new[] { "grammar", "incomplete" })]
		public PcgSplineSet Incomplete => default;
	}
}

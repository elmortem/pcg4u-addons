using System;
using System.Collections.Generic;
using PCG.GraphModel;
using PCG.Points;

namespace PCG.Grammar
{
	[Serializable]
	[PcgNodeInfo("Choose the first matching grammar per segment using a numeric or boolean attribute.",
		DisplayName = "Select Grammar", Category = "Grammar", Tags = new[] { "grammar", "selector", "attributes" })]
	public sealed class SelectGrammarNode : PcgPreviewNode
	{
		[Input]
		[PcgMemberInfo("Oriented segments to classify.")]
		public PcgPointCloud Segments = new();

		[PcgMemberInfo("Match in order. Use $length for the scaled local X length. Range includes both endpoints.")]
		public List<GrammarCriterion> Criteria = new();

		[Input]
		[PcgMemberInfo("Index for unmatched rows. Use -1 for the default grammar.")]
		public int DefaultIndex = -1;

		[Output]
		[PcgMemberInfo("All segments with a zero-based grammarIndex column for Subdivide Segment.")]
		public PcgPointCloud Results => default;

		[Output]
		[PcgMemberInfo("Segments that used the default index.")]
		public PcgPointCloud Unmatched => default;
	}
}

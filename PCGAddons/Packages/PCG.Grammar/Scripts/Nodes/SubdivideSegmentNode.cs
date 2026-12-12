using System;
using System.Collections.Generic;
using PCG.GraphModel;
using PCG.Instances;
using PCG.Points;

namespace PCG.Grammar
{
	[Serializable]
	[PcgNodeInfo("Fits a grammar to oriented point bounds. Outputs a point per module and the incomplete source segments.",
		DisplayName = "Subdivide Segment", Category = "Grammar", Tags = new[] { "grammar", "modules", "segments", "subdivide" })]
	public sealed class SubdivideSegmentNode : GrammarFitNode
	{
		[Input]
		[PcgMemberInfo("Source points. The bounds define the length and the center of each segment.", Tags = new[] { "grammar", "segments" })]
		public PcgPointCloud Segments = new();

		[PcgMemberInfo("Alternatives selected by the grammarIndex attribute. Use Grammar for missing or negative indices. Leave empty to ignore grammarIndex.")]
		public List<string> Grammars = new();

		[Input]
		[PcgMemberInfo("Length for points without bounds. Use zero to require bounds.", Tags = new[] { "grammar", "defaultlength" })]
		public float DefaultLength;

		[Input]
		[PcgMemberInfo("Use the negative direction of the segment axis.", Tags = new[] { "grammar", "flip" })]
		public bool Flip;

		[Output]
		[PcgMemberInfo("One point per module with placement, symbol, size and source attributes.", Tags = new[] { "grammar", "results" })]
		public PcgPointCloud Results => default;

		[Output]
		[PcgMemberInfo("Original segments with a gap or an invalid length.", Tags = new[] { "grammar", "incomplete" })]
		public PcgPointCloud Incomplete => default;

		[Output]
		[PcgMemberInfo("Optional prefab rules for Game Objects By Attribute. Set its selector to symbol.", Tags = new[] { "grammar", "prefabs" })]
		public List<AttributeRuleEntry> Rules => default;
	}
}

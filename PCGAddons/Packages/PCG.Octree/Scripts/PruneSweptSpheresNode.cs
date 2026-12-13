using PCG.Attributes;
using PCG.GraphModel;
using PCG.Points;

namespace PCG.Octree
{
	[System.Serializable]
	[PcgNodeInfo("Rejects overlapping 3D motion envelopes in a stable order.",
		DisplayName = "Prune Swept Spheres", Category = "Select Points",
		Tags = new[] { "octree", "motion", "capsule", "clearance", "overlap" })]
	public sealed class PruneSweptSpheresNode : PcgPreviewNode
	{
		[Input]
		[PcgMemberInfo("Candidate spheres. Each point is the start of a path.")]
		public PcgPointCloud Points = new();

		[Input]
		[PcgMemberInfo("Obstacles that always take precedence. These rows do not enter the outputs.")]
		public PcgPointCloud Fixed = new();

		[Input]
		[PcgMemberInfo("Positive Float radius in metres. Include scale and lateral motion in this value.")]
		public string RadiusSelector = "radius";

		[Input]
		[PcgMemberInfo("Float3 path end in the same space as the point. Leave empty for static spheres.")]
		public string EndSelector = "";

		[Input]
		[PcgMemberInfo("Optional numeric selector. Larger values take precedence.")]
		public string PrioritySelector = "";

		[Input]
		[PcgMemberInfo("Comma-separated keys in ascending order. Use numeric, Boolean or string selectors.")]
		public string TieSelectors = "";

		[Input]
		[PcgMemberInfo("Additional minimum gap in metres. Contact at this distance is permitted.")]
		public float Clearance;

		[Output]
		[PcgMemberInfo("Candidates that have sufficient clearance, in input order.")]
		public PcgPointCloud Accepted => default;

		[Output]
		[PcgMemberInfo("Blocked candidates in input order.")]
		public PcgPointCloud Rejected => default;

		[Output]
		[PcgMemberInfo("Source indices, first blocker, axis distance and missing clearance per rejected row.")]
		public PcgAttributeSet Conflicts => default;
	}
}

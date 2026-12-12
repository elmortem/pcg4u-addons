using System;
using PCG.GraphModel;
using PCG.Points;
using PCG.Polygons;

namespace PCG.Grammar
{
	[Serializable]
	[PcgNodeInfo("Fit a reusable cross-section and its longitudinal rules to oriented segment points.",
		DisplayName = "Assign Definition", Category = "Grammar", Tags = new[] { "grammar", "slots", "footprint", "modules" })]
	public sealed class AssignDefinitionNode : PcgPreviewNode
	{
		[Input]
		[PcgMemberInfo("Local X segments from Spline To Segment or Region Edges To Segments.")]
		public PcgPointCloud Segments = new();

		[Input]
		[PcgMemberInfo("Reusable cross-section, module set and longitudinal rules.")]
		public GrammarDefinition Definition;

		[PcgMemberInfo("Float attribute for the full width of each cross-section. Empty uses Definition Width.")]
		public string WidthAttribute = "pcg.width";

		[Input]
		[PcgMemberInfo("Seed for section and slot choices.")]
		public int Seed = 1;

		[Input]
		[PcgMemberInfo("Maximum slots and modules per input segment.")]
		public int MaxModules = 100000;

		[Output]
		[PcgMemberInfo("All module points. Connect to Spawn Modules or Geometry.")]
		public PcgPointCloud Results => default;

		[Output]
		[PcgMemberInfo("One oriented segment per slot, including slots without a rule.")]
		public PcgPointCloud Slots => default;

		[Output]
		[PcgMemberInfo("One projected region per valid cross-section. Use Region Boolean for a union.")]
		public RegionSet Footprint => default;

		[Output]
		[PcgMemberInfo("Source segments with missing slots, invalid joins or unfilled module rows.")]
		public PcgPointCloud Incomplete => default;

		[Output]
		[PcgMemberInfo("Shared prefab bindings for Spawn Modules.")]
		public ModuleSet Modules => default;
	}
}

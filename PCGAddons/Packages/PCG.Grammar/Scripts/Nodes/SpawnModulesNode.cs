using System;
using System.Collections.Generic;
using PCG.GraphModel;
using PCG.Instances;
using PCG.Points;

namespace PCG.Grammar
{
	[Serializable]
	[PcgNodeInfo("Bind laid-out modules to prefabs using symbolHash or the module index.",
		DisplayName = "Spawn Modules", Category = "Grammar", Tags = new[] { "grammar", "instances", "modules", "prefabs" })]
	public sealed class SpawnModulesNode : PcgPreviewNode
	{
		[PcgMemberInfo("Enable output.")]
		public bool Enabled = true;

		[PcgMemberInfo("Emit instance data without creating scene objects.")]
		public bool DataOnly;

		[Input]
		[PcgMemberInfo("Module points with symbol or symbolHash and optional scale3.")]
		public PcgPointCloud Points = new();

		[Input]
		[PcgMemberInfo("Use the same set as Subdivide Segment or select prefabs by matching symbol names.")]
		public ModuleSet ModuleSet;

		[PcgMemberInfo("Inline prefab bindings when Module Set is empty.")]
		public List<GrammarModule> Modules = new();

		[Output]
		[PcgMemberInfo("Prefab instances with the original rotations, pivots and stretch factors.")]
		public List<GameObjectInstanceData> Results => default;

		[Output]
		[PcgMemberInfo("Points without a unique symbol binding or a prefab.")]
		public PcgPointCloud Unmatched => default;
	}
}

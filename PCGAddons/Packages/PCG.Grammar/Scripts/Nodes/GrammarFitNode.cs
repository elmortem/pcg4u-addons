using System;
using System.Collections.Generic;
using PCG.GraphModel;

namespace PCG.Grammar
{
	[Serializable]
	public abstract class GrammarFitNode : PcgPreviewNode
	{
		[Input]
		[PcgMemberInfo("Grammar for each input. Use commas to separate modules.", Tags = new[] { "grammar", "pattern" })]
		public string Grammar = "A*";

		[Input]
		[PcgMemberInfo("Optional shared module definitions. This asset takes precedence over the inline list.", Tags = new[] { "grammar", "moduleset" })]
		public ModuleSet ModuleSet;

		[PcgMemberInfo("Module definitions for this node when Module Set is empty.", Tags = new[] { "grammar", "modules" })]
		public List<GrammarModule> Modules = new() { new GrammarModule { Symbol = "A", Scalable = true } };

		[NodeEnum]
		[PcgMemberInfo("Local axis of the input segment and the module length.", Tags = new[] { "grammar", "axis" })]
		public GrammarAxis Axis;

		[Input]
		[PcgMemberInfo("Seed for weighted selection.", Tags = new[] { "grammar", "seed" })]
		public int Seed = 1;

		[PcgMemberInfo("Integer attribute for the random seed. If absent, use the source position.", Tags = new[] { "grammar", "seedattribute" })]
		public string SeedAttribute = "id";

		[NodeEnum]
		[PcgMemberInfo("How to divide the remaining length between scalable modules.", Tags = new[] { "grammar", "remainder" })]
		public GrammarRemainder Remainder;

		[NodeEnum]
		[PcgMemberInfo("Alignment when no module can take the remaining length.", Tags = new[] { "grammar", "alignment" })]
		public GrammarAlignment Alignment;

		[Input]
		[PcgMemberInfo("Warn when the stretch ratio exceeds this value. Zero disables the warning.", Tags = new[] { "grammar", "maxstretch" })]
		public float MaxStretch;

		[Input]
		[PcgMemberInfo("Maximum allowed length error in world units.", Tags = new[] { "grammar", "tolerance" })]
		public float Tolerance = 0.001f;

		[Input]
		[PcgMemberInfo("Maximum modules per segment. Report an error instead of publishing a truncated segment.", Tags = new[] { "grammar", "maxmodules" })]
		public int MaxModules = 100000;

		[PcgMemberInfo("Suppress the warning for unfilled segments. The Incomplete output remains available.", Tags = new[] { "grammar", "acceptincomplete" })]
		public bool AcceptIncomplete;
	}
}

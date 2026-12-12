using System;
using PCG.GraphModel;

namespace PCG.Grammar
{
	[Serializable]
	[PcgNodeInfo("Parses a grammar string and shows the parse tree, the minimum module count and the errors.",
		DisplayName = "Print Grammar", Category = "Grammar", Tags = new[] { "grammar", "debug", "print" })]
	public class PrintGrammarNode : PcgNode
	{
		[PcgMemberInfo("Grammar string. Example: P,[A,P]*", Tags = new[] { "grammar", "string" })]
		public string Grammar = "P,[A,P]*";
	}
}

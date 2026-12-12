using System.Collections.Generic;

namespace PCG.Grammar
{
	public sealed class GrammarChoiceNode : GrammarNode
	{
		public List<GrammarNode> Alternatives = new();
		public List<float> Weights = new();

		public GrammarChoiceNode() : base(GrammarNodeKind.Choice)
		{
		}

		public override void Accept(IGrammarNodeVisitor visitor) => visitor.Visit(this);
	}
}

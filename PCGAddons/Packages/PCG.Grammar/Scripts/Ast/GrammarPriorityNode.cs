using System.Collections.Generic;

namespace PCG.Grammar
{
	public sealed class GrammarPriorityNode : GrammarNode
	{
		public List<GrammarNode> Alternatives = new();

		public GrammarPriorityNode() : base(GrammarNodeKind.Priority)
		{
		}

		public override void Accept(IGrammarNodeVisitor visitor) => visitor.Visit(this);
	}
}

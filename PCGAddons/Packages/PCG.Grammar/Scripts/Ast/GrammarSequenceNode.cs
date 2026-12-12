using System.Collections.Generic;

namespace PCG.Grammar
{
	public sealed class GrammarSequenceNode : GrammarNode
	{
		public List<GrammarNode> Items = new();

		public GrammarSequenceNode() : base(GrammarNodeKind.Sequence)
		{
		}

		public override void Accept(IGrammarNodeVisitor visitor) => visitor.Visit(this);
	}
}

namespace PCG.Grammar
{
	public sealed class GrammarSymbolNode : GrammarNode
	{
		public string Name;

		public GrammarSymbolNode() : base(GrammarNodeKind.Symbol)
		{
		}

		public override void Accept(IGrammarNodeVisitor visitor) => visitor.Visit(this);
	}
}

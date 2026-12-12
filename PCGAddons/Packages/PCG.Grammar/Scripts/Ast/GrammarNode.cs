namespace PCG.Grammar
{
	public abstract class GrammarNode
	{
		public GrammarNodeKind Kind;
		public int Position;
		public int Length;
		public float MinSize;

		protected GrammarNode(GrammarNodeKind kind)
		{
			Kind = kind;
		}

		public abstract void Accept(IGrammarNodeVisitor visitor);
	}
}

namespace PCG.Grammar
{
	public sealed class GrammarRepeatNode : GrammarNode
	{
		public const int Unbounded = -1;
		public GrammarNode Inner;
		public int Min;
		public int Max;

		public GrammarRepeatNode() : base(GrammarNodeKind.Repeat)
		{
		}

		public override void Accept(IGrammarNodeVisitor visitor) => visitor.Visit(this);
	}
}

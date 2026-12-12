namespace PCG.Grammar
{
	public readonly struct GrammarToken
	{
		public readonly GrammarTokenKind Kind;
		public readonly string Text;
		public readonly int Position;
		public readonly int Length;

		public GrammarToken(GrammarTokenKind kind, string text, int position)
		{
			Kind = kind;
			Text = text;
			Position = position;
			Length = text.Length;
		}
	}
}

namespace PCG.Grammar
{
	public readonly struct GrammarPlacement
	{
		public readonly int Symbol;
		public readonly float Center;
		public readonly float Length;
		public readonly float Stretch;

		public GrammarPlacement(int symbol, float center, float length, float stretch)
		{
			Symbol = symbol;
			Center = center;
			Length = length;
			Stretch = stretch;
		}
	}
}

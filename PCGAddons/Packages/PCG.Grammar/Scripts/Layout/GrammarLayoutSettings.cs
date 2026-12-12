namespace PCG.Grammar
{
	public sealed class GrammarLayoutSettings
	{
		public GrammarRemainder Remainder;
		public GrammarAlignment Alignment;
		public float MaxStretch;
		public float Tolerance = 0.001f;
		public int MaxModules = 100000;
	}
}

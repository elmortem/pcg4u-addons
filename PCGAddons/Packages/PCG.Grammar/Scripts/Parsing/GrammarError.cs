namespace PCG.Grammar
{
	public sealed class GrammarError
	{
		public int Position;
		public int Length;
		public string Message;

		public override string ToString() => $"at {Position}: {Message}";
	}
}

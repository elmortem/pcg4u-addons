using System.Collections.Generic;

namespace PCG.Grammar
{
	public sealed class GrammarParseResult
	{
		public GrammarNode Ast;
		public readonly List<GrammarError> Errors = new();
		public readonly List<string> Symbols = new();
		public bool Success => Errors.Count == 0;
	}
}

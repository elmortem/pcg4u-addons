using System.Collections.Generic;

namespace PCG.Grammar
{
	public static class GrammarParser
	{
		public static GrammarParseResult Parse(string text)
		{
			var result = new GrammarParseResult();
			var tokens = new List<GrammarToken>();
			if (GrammarTokenizer.Tokenize(text, tokens, result.Errors))
			{
				result.Ast = new GrammarReader(tokens, result).Read();
			}
			return result;
		}
	}
}

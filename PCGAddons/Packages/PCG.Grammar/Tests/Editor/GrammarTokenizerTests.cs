using NUnit.Framework;
using System.Collections.Generic;

namespace PCG.Grammar.Tests
{
	public class GrammarTokenizerTests
	{
		[Test]
		public void TracksPositionsAfterWhitespace()
		{
			var tokens = new List<GrammarToken>();
			var errors = new List<GrammarError>();
			Assert.IsTrue(GrammarTokenizer.Tokenize(" \t_K2,\nB2_C 2:0.5", tokens, errors));
			CollectionAssert.AreEqual(new[] { "_K2", ",", "B2_C", "2", ":", "0.5", "" }, tokens.ConvertAll(token => token.Text));
			CollectionAssert.AreEqual(new[] { 2, 5, 7, 12, 13, 14, 17 }, tokens.ConvertAll(token => token.Position));
			Assert.AreEqual(GrammarTokenKind.Number, tokens[5].Kind);
			Assert.AreEqual(GrammarTokenKind.End, tokens[6].Kind);
		}

		[Test]
		public void StopsAtInvalidCharacter()
		{
			var tokens = new List<GrammarToken>();
			var errors = new List<GrammarError>();
			Assert.IsFalse(GrammarTokenizer.Tokenize("A;B", tokens, errors));
			Assert.AreEqual(GrammarTokenKind.Invalid, tokens[1].Kind);
			Assert.AreEqual(1, errors[0].Position);
		}
	}
}

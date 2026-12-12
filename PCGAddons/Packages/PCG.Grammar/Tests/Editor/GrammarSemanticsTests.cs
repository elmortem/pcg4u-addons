using NUnit.Framework;

namespace PCG.Grammar.Tests
{
	public class GrammarSemanticsTests
	{
		[Test]
		public void ReportsEachUnknownSymbolOnce()
		{
			var result = GrammarParser.Parse("A,X,X,Y");
			Assert.IsFalse(GrammarSemantics.Check(result.Ast, name => name == "A", _ => 1f, result.Errors));
			Assert.AreEqual(2, result.Errors.Count);
			Assert.AreEqual("at 2: unknown symbol 'X'", result.Errors[0].ToString());
			Assert.AreEqual(6, result.Errors[1].Position);
		}

		[TestCase("[A*]*", 1f)]
		[TestCase("[A*]+", 1f)]
		[TestCase("A*", 0f)]
		public void RejectsZeroLengthRepetition(string text, float size)
		{
			var result = GrammarParser.Parse(text);
			Assert.IsFalse(GrammarSemantics.Check(result.Ast, null, _ => size, result.Errors));
			StringAssert.Contains("infinite repeat", result.Errors[0].Message);
		}

		[Test]
		public void AllowsUnboundSymbolsInPrintMode()
		{
			var result = GrammarParser.Parse("A*");
			Assert.IsTrue(GrammarSemantics.Check(result.Ast, null, _ => 1f, result.Errors));
		}
	}
}

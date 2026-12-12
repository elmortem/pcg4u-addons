using NUnit.Framework;

namespace PCG.Grammar.Tests
{
	public class GrammarMinSizeTests
	{
		[TestCase("A", 1)]
		[TestCase("A,B", 2)]
		[TestCase("A*", 0)]
		[TestCase("A+", 1)]
		[TestCase("A3", 3)]
		[TestCase("[A,B]3", 6)]
		[TestCase("<A,[B,C]>", 1)]
		[TestCase("{A,[B,C]}", 1)]
		public void ComputesCount(string text, int count)
		{
			Assert.AreEqual(count, GrammarMinSize.Compute(GrammarParser.Parse(text).Ast, _ => 1));
		}

		[Test]
		public void ComputesMetricMinimum()
		{
			var ast = GrammarParser.Parse("[A,B]2").Ast;
			Assert.AreEqual(7f, GrammarMinSize.Compute(ast, name => name == "A" ? 2.5f : 1f));
		}
	}
}

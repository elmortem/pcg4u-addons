using NUnit.Framework;

namespace PCG.Grammar.Tests
{
	public class GrammarParserTests
	{
		[TestCase("A", GrammarNodeKind.Symbol)]
		[TestCase("A,B", GrammarNodeKind.Sequence)]
		[TestCase("A*", GrammarNodeKind.Repeat)]
		[TestCase("A+", GrammarNodeKind.Repeat)]
		[TestCase("A3", GrammarNodeKind.Repeat)]
		[TestCase("[A,B]", GrammarNodeKind.Sequence)]
		[TestCase("[A,B]3", GrammarNodeKind.Repeat)]
		[TestCase("[A,B]*", GrammarNodeKind.Repeat)]
		[TestCase("[A,B]+", GrammarNodeKind.Repeat)]
		[TestCase("<A,B,C>", GrammarNodeKind.Priority)]
		[TestCase("{[A,P]:2,[BL,P]:1}*", GrammarNodeKind.Repeat)]
		[TestCase("P,[A,P]*", GrammarNodeKind.Sequence)]
		[TestCase("[<A,B>,P]3", GrammarNodeKind.Repeat)]
		[TestCase("{A:0.5,B}", GrammarNodeKind.Choice)]
		[TestCase("G,[F]*,R", GrammarNodeKind.Sequence)]
		[TestCase("P , [ A , P ] *", GrammarNodeKind.Sequence)]
		[TestCase("[[<A,[B,C]>,P]*,X]", GrammarNodeKind.Sequence)]
		[TestCase("<A>", GrammarNodeKind.Symbol)]
		[TestCase("{A}", GrammarNodeKind.Symbol)]
		[TestCase("[A]", GrammarNodeKind.Symbol)]
		[TestCase("[A*]*", GrammarNodeKind.Repeat)]
		[TestCase("A,[B,C],D", GrammarNodeKind.Sequence)]
		[TestCase("{[B*]:0.0000001,<A,C>}", GrammarNodeKind.Choice)]
		[TestCase("Window2,Plank_12", GrammarNodeKind.Sequence)]
		public void ParsesAndRoundTrips(string text, GrammarNodeKind kind)
		{
			var parsed = GrammarParser.Parse(text);
			Assert.IsTrue(parsed.Success, string.Join("\n", parsed.Errors));
			Assert.AreEqual(kind, parsed.Ast.Kind);
			string canonical = GrammarPrinter.Print(parsed.Ast);
			var copy = GrammarParser.Parse(canonical);
			Assert.IsTrue(copy.Success, canonical);
			Assert.IsTrue(GrammarPrinter.StructurallyEqual(parsed.Ast, copy.Ast), canonical);
			CollectionAssert.AreEqual(parsed.Symbols, copy.Symbols);
		}

		[TestCase("", 0)]
		[TestCase("   ", 3)]
		[TestCase("[]", 1)]
		[TestCase("<>", 1)]
		[TestCase("{}", 1)]
		[TestCase("[A,B", 4)]
		[TestCase("A,,B", 2)]
		[TestCase("A*3", 2)]
		[TestCase("[A]0", 3)]
		[TestCase("A0", 1)]
		[TestCase("[A]1.5", 3)]
		[TestCase("[A]2147483648", 3)]
		[TestCase("{A:0}", 3)]
		[TestCase("{A:-1}", 3)]
		[TestCase("{A:}", 3)]
		[TestCase("A B", 2)]
		[TestCase("A;B", 1)]
		[TestCase("A3*", 2)]
		public void ReportsFirstError(string text, int position)
		{
			var parsed = GrammarParser.Parse(text);
			Assert.IsNull(parsed.Ast);
			Assert.AreEqual(1, parsed.Errors.Count);
			Assert.AreEqual(position, parsed.Errors[0].Position);
		}

		[Test]
		public void HonorsSourceRangesAndStableSymbolOrder()
		{
			var parsed = GrammarParser.Parse("  P,[A,P]3  ");
			var seq = (GrammarSequenceNode)parsed.Ast;
			Assert.AreEqual(2, seq.Position);
			Assert.AreEqual(8, seq.Length);
			var repeat = (GrammarRepeatNode)seq.Items[1];
			Assert.AreEqual(4, repeat.Position);
			Assert.AreEqual(6, repeat.Length);
			Assert.AreEqual(3, repeat.Min);
			Assert.AreEqual(3, repeat.Max);
			Assert.AreEqual(5, repeat.Inner.Length);
			CollectionAssert.AreEqual(new[] { "P", "A" }, parsed.Symbols);
		}

		[Test]
		public void ParsesWeights()
		{
			var choice = (GrammarChoiceNode)GrammarParser.Parse("{A:0.5,B}").Ast;
			CollectionAssert.AreEqual(new[] { 0.5f, 1f }, choice.Weights);
			Assert.AreEqual("{A:0.5,B:1}", GrammarPrinter.Print(choice));
		}

		[Test]
		public void RejectsExcessiveNestingWithoutOverflow()
		{
			var parsed = GrammarParser.Parse(new string('[', 5000) + "A" + new string(']', 5000));
			StringAssert.Contains("nesting", parsed.Errors[0].Message);
		}
	}
}

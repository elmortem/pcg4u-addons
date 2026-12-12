using NUnit.Framework;
using PCG.Grammar.Editors;

namespace PCG.Grammar.Tests
{
	public class GrammarPrinterTests
	{
		[Test]
		public void ShowsNestedMinimumCounts()
		{
			var ast = GrammarParser.Parse("P,[A,P]*").Ast;
			GrammarMinSize.Compute(ast, _ => 1f);
			Assert.AreEqual("Seq min=1\n  Symbol P\n  Repeat 0..∞ min=0\n    Seq min=2\n      Symbol A\n      Symbol P", GrammarPrinter.PrintTree(ast));
		}

		[Test]
		public void OnBindReadsTheCurrentGrammar()
		{
			var data = new PrintGrammarNode();
			var executor = new PrintGrammarNodeExecutor { Node = data };
			executor.OnBind();
			StringAssert.StartsWith("OK · min modules 1 · symbols P, A", executor.NodeInfo);
			data.Grammar = "P,[A,P";
			executor.OnBind();
			StringAssert.StartsWith("Error at 6", executor.NodeInfo);
			StringAssert.EndsWith("^", executor.NodeInfo);
			data.Grammar = "[A*]*";
			executor.OnBind();
			StringAssert.Contains("infinite repeat", executor.NodeInfo);
		}
	}
}

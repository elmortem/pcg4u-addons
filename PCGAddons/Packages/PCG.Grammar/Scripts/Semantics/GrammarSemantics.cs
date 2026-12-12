using System;
using System.Collections.Generic;

namespace PCG.Grammar
{
	public static class GrammarSemantics
	{
		public static bool Check(GrammarNode ast, Func<string, bool> isKnown, Func<string, float> sizeOf, List<GrammarError> errors)
		{
			var unknown = new HashSet<string>();
			GrammarMinSize.Compute(ast, sizeOf);
			CheckNode(ast);
			return errors.Count == 0;

			void CheckNode(GrammarNode node)
			{
				switch (node)
				{
					case GrammarSymbolNode symbol:
						if (isKnown != null && !isKnown(symbol.Name) && unknown.Add(symbol.Name))
						{
							AddError(node, $"unknown symbol '{symbol.Name}'");
						}
						break;
					case GrammarRepeatNode repeat:
						CheckNode(repeat.Inner);
						if (repeat.Max == GrammarRepeatNode.Unbounded && repeat.Inner.MinSize <= 0f)
						{
							AddError(node, $"infinite repeat: '{GrammarPrinter.Print(repeat.Inner)}' has zero minimum size");
						}
						break;
					case GrammarSequenceNode sequence:
						sequence.Items.ForEach(CheckNode);
						break;
					case GrammarPriorityNode priority:
						priority.Alternatives.ForEach(CheckNode);
						break;
					case GrammarChoiceNode choice:
						choice.Alternatives.ForEach(CheckNode);
						break;
				}
			}

			void AddError(GrammarNode node, string message)
			{
				errors.Add(new GrammarError { Position = node.Position, Length = node.Length, Message = message });
			}
		}
	}
}

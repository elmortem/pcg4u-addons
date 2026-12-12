using System;
using System.Collections.Generic;

namespace PCG.Grammar
{
	public static class GrammarMinSize
	{
		public static float Compute(GrammarNode ast, Func<string, float> sizeOf)
		{
			float size = 0;
			switch (ast)
			{
				case GrammarSymbolNode symbol:
					size = sizeOf(symbol.Name);
					break;
				case GrammarRepeatNode repeat:
					float inner = Compute(repeat.Inner, sizeOf);
					size = repeat.Min == 0 ? 0 : repeat.Min * inner;
					break;
				case GrammarSequenceNode sequence:
					foreach (var item in sequence.Items)
					{
						size += Compute(item, sizeOf);
					}
					break;
				case GrammarPriorityNode priority:
					size = Minimum(priority.Alternatives, sizeOf);
					break;
				case GrammarChoiceNode choice:
					size = Minimum(choice.Alternatives, sizeOf);
					break;
			}
			ast.MinSize = size;
			return size;
		}

		private static float Minimum(List<GrammarNode> nodes, Func<string, float> sizeOf)
		{
			float min = float.PositiveInfinity;
			foreach (var node in nodes)
			{
				min = Math.Min(min, Compute(node, sizeOf));
			}
			return min;
		}
	}
}

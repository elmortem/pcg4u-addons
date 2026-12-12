using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace PCG.Grammar
{
	public static class GrammarPrinter
	{
		public static string Print(GrammarNode ast)
		{
			var text = new StringBuilder();
			Write(text, ast, false);
			return text.ToString();
		}

		public static bool StructurallyEqual(GrammarNode a, GrammarNode b)
		{
			if (a == null || b == null)
			{
				return a == b;
			}
			return Print(a) == Print(b);
		}

		private static void Write(StringBuilder text, GrammarNode node, bool group)
		{
			if (group)
			{
				text.Append('[');
			}
			switch (node)
			{
				case GrammarSymbolNode symbol:
					text.Append(symbol.Name);
					break;
				case GrammarSequenceNode seq:
					WriteList(text, seq.Items, null);
					break;
				case GrammarRepeatNode repeat:
					bool fixedCount = repeat.Max != GrammarRepeatNode.Unbounded;
					Write(text, repeat.Inner, repeat.Inner is GrammarSequenceNode || repeat.Inner is GrammarRepeatNode
						|| fixedCount && repeat.Inner is GrammarSymbolNode);
					text.Append(fixedCount ? repeat.Min.ToString(CultureInfo.InvariantCulture) : repeat.Min == 0 ? "*" : "+");
					break;
				case GrammarPriorityNode priority:
					text.Append('<');
					WriteList(text, priority.Alternatives, null);
					text.Append('>');
					break;
				case GrammarChoiceNode choice:
					text.Append('{');
					WriteList(text, choice.Alternatives, choice.Weights);
					text.Append('}');
					break;
			}
			if (group)
			{
				text.Append(']');
			}
		}

		private static void WriteList(StringBuilder text, List<GrammarNode> items, List<float> weights)
		{
			for (int i = 0; i < items.Count; i++)
			{
				if (i > 0)
				{
					text.Append(',');
				}
				var item = items[i];
				Write(text, item, item is GrammarSequenceNode ||
					weights != null && (item is GrammarRepeatNode || item is GrammarChoiceNode));
				if (weights != null)
				{
					text.Append(':').Append(Weight(weights[i]));
				}
			}
		}

		private static string Weight(float weight)
		{
			string value = weight.ToString("R", CultureInfo.InvariantCulture);
			int index = value.IndexOf('E');
			if (index < 0)
			{
				return value;
			}
			int point = 1 + int.Parse(value.Substring(index + 1), CultureInfo.InvariantCulture);
			string digits = value.Substring(0, index).Replace(".", string.Empty);
			if (point < 1)
			{
				return "0." + new string('0', -point) + digits;
			}
			return point < digits.Length ? digits.Insert(point, ".") : digits.PadRight(point, '0');
		}

		public static string PrintTree(GrammarNode ast)
		{
			var tree = new StringBuilder();
			Line(ast, 0, string.Empty);
			return tree.ToString();

			void Line(GrammarNode node, int level, string prefix)
			{
				if (level != 0)
				{
					tree.Append('\n');
				}
				tree.Append(' ', level * 2).Append(prefix);
				if (node is GrammarSymbolNode symbol)
				{
					tree.Append("Symbol ").Append(symbol.Name);
					return;
				}

				if (node is GrammarRepeatNode repeat)
				{
					string max = repeat.Max < 0 ? "∞" : repeat.Max.ToString(CultureInfo.InvariantCulture);
					tree.Append("Repeat ").Append(repeat.Min).Append("..").Append(max);
				}
				else
				{
					tree.Append(node is GrammarSequenceNode ? "Seq" : node.Kind.ToString());
				}
				tree.Append(" min=").Append(node.MinSize.ToString("G", CultureInfo.InvariantCulture));
				switch (node)
				{
					case GrammarSequenceNode seq:
						seq.Items.ForEach(child => Line(child, level + 1, string.Empty));
						break;
					case GrammarRepeatNode repeated:
						Line(repeated.Inner, level + 1, string.Empty);
						break;
					case GrammarPriorityNode priority:
						priority.Alternatives.ForEach(child => Line(child, level + 1, string.Empty));
						break;
					case GrammarChoiceNode choice:
						for (int i = 0; i < choice.Alternatives.Count; i++)
						{
							Line(choice.Alternatives[i], level + 1, $"[w={Weight(choice.Weights[i])}] ");
						}
						break;
				}
			}
		}
	}
}

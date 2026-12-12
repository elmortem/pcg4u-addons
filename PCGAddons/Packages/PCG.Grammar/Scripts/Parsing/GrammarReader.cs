using System.Collections.Generic;
using System.Globalization;

namespace PCG.Grammar
{
	internal sealed class GrammarReader
	{
		private const int MaxDepth = 128;
		private readonly List<GrammarToken> _tokens;
		private readonly GrammarParseResult _result;
		private readonly HashSet<string> _symbols = new();
		private int _index;
		private GrammarToken Current => _tokens[_index];
		private int End => _tokens[_index - 1].Position + _tokens[_index - 1].Length;

		public GrammarReader(List<GrammarToken> tokens, GrammarParseResult result)
		{
			_tokens = tokens;
			_result = result;
		}

		public GrammarNode Read()
		{
			if (Current.Kind == GrammarTokenKind.End)
			{
				return Error(Current, "empty grammar");
			}

			return ReadList(Current.Position, GrammarTokenKind.End, 0);
		}

		private GrammarNode ReadList(int start, GrammarTokenKind close, int depth)
		{
			if (depth > MaxDepth)
			{
				return Error(Current, $"nesting exceeds {MaxDepth} groups");
			}
			if (Current.Kind == close)
			{
				return Error(Current, "empty group");
			}

			var items = new List<GrammarNode>();
			bool weighted = close == GrammarTokenKind.CloseBrace;
			var weights = weighted ? new List<float>() : null;

			while (true)
			{
				var item = ReadItem(depth, weighted);
				if (item == null)
				{
					return null;
				}
				items.Add(item);

				if (weighted)
				{
					float weight = 1f;
					if (Take(GrammarTokenKind.Colon))
					{
						var token = Current;
						if (!Take(GrammarTokenKind.Number))
						{
							return Error(token, "expected weight");
						}
						if (!float.TryParse(token.Text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out weight)
							|| !float.IsFinite(weight) || weight <= 0f)
						{
							return Error(token, "weight must be greater than 0 and finite");
						}
					}
					weights.Add(weight);
				}

				if (!Take(GrammarTokenKind.Comma))
				{
					break;
				}
			}

			if (close != GrammarTokenKind.End)
			{
				if (!Take(close))
				{
					string expected = close == GrammarTokenKind.CloseBrace ? "}" : close == GrammarTokenKind.CloseAngle ? ">" : "]";
					return Error(Current, $"expected '{expected}' or ','");
				}
			}
			else if (Current.Kind != GrammarTokenKind.End)
			{
				return Error(Current, "expected ',' or end of grammar");
			}

			if (items.Count == 1)
			{
				return items[0];
			}

			GrammarNode result = close switch
			{
				GrammarTokenKind.CloseAngle => new GrammarPriorityNode { Alternatives = items },
				GrammarTokenKind.CloseBrace => new GrammarChoiceNode { Alternatives = items, Weights = weights },
				_ => new GrammarSequenceNode { Items = items }
			};
			result.Position = start;
			result.Length = End - start;
			return result;
		}

		private GrammarNode ReadItem(int depth, bool weighted)
		{
			var token = Current;
			GrammarNode atom;
			if (Take(GrammarTokenKind.Symbol))
			{
				string name = token.Text;
			bool compact = CompactCount(name);
				if (compact)
				{
					name = name.Substring(0, 1);
				}
				if (_symbols.Add(name))
				{
					_result.Symbols.Add(name);
				}
				atom = new GrammarSymbolNode { Name = name, Position = token.Position, Length = name.Length };
				if (compact)
				{
					var count = new GrammarToken(GrammarTokenKind.Number, token.Text.Substring(1), token.Position + 1);
					return Repeat(atom, token.Position, count);
				}
			}
			else if (Take(GrammarTokenKind.OpenBracket))
			{
				atom = ReadList(token.Position, GrammarTokenKind.CloseBracket, depth + 1);
			}
			else if (Take(GrammarTokenKind.OpenAngle))
			{
				atom = ReadList(token.Position, GrammarTokenKind.CloseAngle, depth + 1);
			}
			else if (!weighted && Take(GrammarTokenKind.OpenBrace))
			{
				atom = ReadList(token.Position, GrammarTokenKind.CloseBrace, depth + 1);
			}
			else
			{
				return Error(token, weighted ? "expected symbol, '[' or '<'" : "expected symbol, '[', '<' or '{'");
			}

			if (atom == null || weighted)
			{
				return atom;
			}
			var quantifier = Current;
			if (Take(GrammarTokenKind.Star) || Take(GrammarTokenKind.Plus) || Take(GrammarTokenKind.Number))
			{
				return Repeat(atom, token.Position, quantifier);
			}
			return atom;
		}

		private static bool CompactCount(string name)
		{
			if (name.Length < 2 || name[0] == '_')
			{
				return false;
			}
			for (int i = 1; i < name.Length; i++)
			{
				if (name[i] < '0' || name[i] > '9')
				{
					return false;
				}
			}
			return true;
		}

		private GrammarNode Repeat(GrammarNode atom, int start, GrammarToken token)
		{
			int min = token.Kind == GrammarTokenKind.Star ? 0 : 1;
			int max = GrammarRepeatNode.Unbounded;
			if (token.Kind == GrammarTokenKind.Number)
			{
				if (!int.TryParse(token.Text, NumberStyles.None, CultureInfo.InvariantCulture, out min) || min < 1)
				{
					return Error(token, "quantifier must be 1 or more");
				}
				max = min;
			}
			return new GrammarRepeatNode { Inner = atom, Min = min, Max = max, Position = start, Length = End - start };
		}

		private bool Take(GrammarTokenKind kind)
		{
			if (Current.Kind != kind)
			{
				return false;
			}
			_index++;
			return true;
		}

		private GrammarNode Error(GrammarToken token, string message)
		{
			_result.Errors.Add(new GrammarError { Position = token.Position, Length = token.Length, Message = message });
			return null;
		}
	}
}

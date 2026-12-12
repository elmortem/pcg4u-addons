using System.Collections.Generic;

namespace PCG.Grammar
{
	public static class GrammarTokenizer
	{
		public static bool Tokenize(string text, List<GrammarToken> tokens, List<GrammarError> errors)
		{
			tokens.Clear();
			text ??= string.Empty;
			int i = 0;
			while (i < text.Length)
			{
				int start = i;
				char c = text[i++];
				if (char.IsWhiteSpace(c))
				{
					continue;
				}

				GrammarTokenKind kind;
				if (Letter(c))
				{
					while (i < text.Length && (Letter(text[i]) || Digit(text[i])))
					{
						i++;
					}
					kind = GrammarTokenKind.Symbol;
				}
				else if (Digit(c))
				{
					while (i < text.Length && Digit(text[i]))
					{
						i++;
					}
					if (i + 1 < text.Length && text[i] == '.' && Digit(text[i + 1]))
					{
						i++;
						while (i < text.Length && Digit(text[i]))
						{
							i++;
						}
					}
					kind = GrammarTokenKind.Number;
				}
				else
				{
					kind = Punctuation(c);
				}

				tokens.Add(new GrammarToken(kind, text.Substring(start, i - start), start));
				if (kind == GrammarTokenKind.Invalid)
				{
					errors.Add(new GrammarError { Position = start, Length = 1, Message = $"invalid character '{c}'" });
					return false;
				}
			}

			tokens.Add(new GrammarToken(GrammarTokenKind.End, string.Empty, i));
			return true;
		}

		private static bool Letter(char c) => c >= 'a' && c <= 'z' || c >= 'A' && c <= 'Z' || c == '_';
		private static bool Digit(char c) => c >= '0' && c <= '9';

		private static GrammarTokenKind Punctuation(char c) => c switch
		{
			',' => GrammarTokenKind.Comma,
			':' => GrammarTokenKind.Colon,
			'*' => GrammarTokenKind.Star,
			'+' => GrammarTokenKind.Plus,
			'[' => GrammarTokenKind.OpenBracket,
			']' => GrammarTokenKind.CloseBracket,
			'<' => GrammarTokenKind.OpenAngle,
			'>' => GrammarTokenKind.CloseAngle,
			'{' => GrammarTokenKind.OpenBrace,
			'}' => GrammarTokenKind.CloseBrace,
			_ => GrammarTokenKind.Invalid
		};
	}
}

using System;
using System.Collections.Generic;
using System.Threading;

namespace PCG.Grammar
{
	public sealed class GrammarProgram
	{
		private readonly Dictionary<string, int> _indices = new(StringComparer.Ordinal);
		private readonly GrammarPart[] _parts;
		private readonly GrammarParseResult _parsed;

		public IReadOnlyList<GrammarError> Errors => _parsed.Errors;
		public bool Success => _parsed.Success;
		public GrammarPart this[int index] => _parts[index];
		internal GrammarNode Root => _parsed.Ast;

		public GrammarProgram(string grammar, IReadOnlyList<GrammarPart> parts)
		{
			_parsed = GrammarParser.Parse(grammar);
			_parts = new GrammarPart[parts.Count];
			for (int i = 0; i < parts.Count; i++)
			{
				var part = parts[i];
				_parts[i] = part;
				if (string.IsNullOrEmpty(part.Symbol) || GrammarParser.Parse(part.Symbol).Ast is not GrammarSymbolNode symbol
					|| symbol.Name != part.Symbol)
				{
					_parsed.Errors.Add(new GrammarError { Message = $"invalid module symbol '{part.Symbol}' at index {i}" });
					continue;
				}
				if (!_indices.TryAdd(part.Symbol, i))
				{
					_parsed.Errors.Add(new GrammarError { Message = $"duplicate module '{part.Symbol}'" });
				}
				if (part.Size <= 0 || !float.IsFinite(part.Size))
				{
					_parsed.Errors.Add(new GrammarError { Message = $"module '{part.Symbol}' requires a finite positive size" });
				}
			}

			if (_parsed.Ast != null)
			{
				GrammarSemantics.Check(_parsed.Ast, _indices.ContainsKey,
					name => _indices.TryGetValue(name, out var index) ? _parts[index].Size : 0f, _parsed.Errors);
			}
		}

		internal int IndexOf(string symbol) => _indices[symbol];

		public GrammarLayout Fit(float length, int seed, GrammarLayoutSettings settings, CancellationToken ct = default)
		{
			ct.ThrowIfCancellationRequested();
			if (!Success)
			{
				return new GrammarLayout { Error = Errors[0].ToString(), Incomplete = true };
			}
			if (!float.IsFinite(length) || length <= 0f)
			{
				return new GrammarLayout { Error = "segment length must be positive and finite", Incomplete = true };
			}
			if (settings.MaxModules <= 0 || settings.Tolerance < 0 || !float.IsFinite(settings.Tolerance)
				|| settings.MaxStretch < 0 || !float.IsFinite(settings.MaxStretch))
			{
				return new GrammarLayout { Error = "invalid module limit, tolerance or stretch limit", Incomplete = true };
			}

			return new GrammarSolver(this, settings, seed, ct).Solve(length);
		}
	}
}

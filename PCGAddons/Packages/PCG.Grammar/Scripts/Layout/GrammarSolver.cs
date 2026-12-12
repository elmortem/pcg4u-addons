using System;
using System.Collections.Generic;
using System.Threading;
using PCG.Utilities;

namespace PCG.Grammar
{
	internal sealed class GrammarSolver
	{
		private readonly GrammarProgram _program;
		private readonly GrammarLayoutSettings _settings;
		private readonly CancellationToken _ct;
		private readonly List<int> _selected = new();
		private Unity.Mathematics.Random _random;
		private double _used;
		private int _visits;
		private bool _limited;

		internal GrammarSolver(GrammarProgram program, GrammarLayoutSettings settings, int seed, CancellationToken ct)
		{
			_program = program;
			_settings = settings;
			_ct = ct;
			_random = PcgRandom.Create(seed);
		}

		internal GrammarLayout Solve(float length)
		{
			var result = new GrammarLayout();
			if (!Expand(_program.Root, (double)length + _settings.Tolerance))
			{
				result.Incomplete = true;
				result.Remaining = length;
				if (_limited)
				{
					result.Error = "module limit exceeded";
				}
				return result;
			}

			int first = -1;
			int last = -1;
			int count = 0;
			double scalableSize = 0;
			for (int i = 0; i < _selected.Count; i++)
			{
				_ct.ThrowIfCancellationRequested();
				var part = _program[_selected[i]];
				if (!part.Scalable)
				{
					continue;
				}
				if (first < 0)
				{
					first = i;
				}
				last = i;
				count++;
				scalableSize += part.Size;
			}

			double remainder = Math.Max(0, length - _used);
			result.Remaining = count == 0 ? (float)remainder : 0;
			result.Incomplete = _selected.Count == 0 || result.Remaining > _settings.Tolerance;
			double cursor = _settings.Alignment switch
			{
				GrammarAlignment.Center => result.Remaining * 0.5,
				GrammarAlignment.End => result.Remaining,
				_ => 0d
			};
			result.Placements.Capacity = _selected.Count;
			for (int i = 0; i < _selected.Count; i++)
			{
				_ct.ThrowIfCancellationRequested();
				int symbol = _selected[i];
				var part = _program[symbol];
				double size = part.Size;
				if (part.Scalable)
				{
					double fraction = _settings.Remainder switch
					{
						GrammarRemainder.Equal => 1d / count,
						GrammarRemainder.FirstOnly => i == first ? 1d : 0d,
						GrammarRemainder.LastOnly => i == last ? 1d : 0d,
						_ => size / scalableSize
					};
					size += remainder * fraction;
				}
				float stretch = (float)(size / part.Size);
				if (!float.IsFinite(stretch))
				{
					return new GrammarLayout { Error = "module stretch overflow", Incomplete = true, Remaining = length };
				}
				result.Overstretched |= _settings.MaxStretch > 0 && stretch > _settings.MaxStretch;
				result.Placements.Add(new GrammarPlacement(symbol, (float)(cursor + size * 0.5), (float)size, stretch));
				cursor += size;
			}
			return result;
		}

		private bool Expand(GrammarNode node, double end)
		{
			if ((_visits++ & 1023) == 0)
			{
				_ct.ThrowIfCancellationRequested();
			}
			if (_used + node.MinSize > end)
			{
				return false;
			}

			switch (node)
			{
				case GrammarSymbolNode symbol:
					if (_selected.Count >= _settings.MaxModules)
					{
						_limited = true;
						return false;
					}
					int index = _program.IndexOf(symbol.Name);
					_selected.Add(index);
					_used += _program[index].Size;
					return true;
				case GrammarSequenceNode sequence:
					double reserve = 0;
					foreach (var item in sequence.Items)
					{
						reserve += item.MinSize;
					}
					foreach (var item in sequence.Items)
					{
						reserve -= item.MinSize;
						if (!Expand(item, end - reserve))
						{
							return false;
						}
					}
					return true;
				case GrammarRepeatNode repeat:
					int iterations = 0;
					while (repeat.Max < 0 || iterations < repeat.Max)
					{
						double bound = end - Math.Max(0, repeat.Min - iterations - 1) * (double)repeat.Inner.MinSize;
						if (_used + repeat.Inner.MinSize > bound)
						{
							break;
						}
						double before = _used;
						if (!Expand(repeat.Inner, bound))
						{
							return false;
						}
						iterations++;
						if (_used == before && repeat.Inner.MinSize == 0 && repeat.Max >= 0)
						{
							break;
						}
					}
					return iterations >= repeat.Min || repeat.Inner.MinSize == 0;
				case GrammarPriorityNode priority:
					foreach (var option in priority.Alternatives)
					{
						if (_used + option.MinSize <= end)
						{
							return Expand(option, end);
						}
					}
					return false;
				case GrammarChoiceNode choice:
					double total = 0;
					for (int i = 0; i < choice.Alternatives.Count; i++)
					{
						if (_used + choice.Alternatives[i].MinSize <= end)
						{
							total += choice.Weights[i];
						}
					}
					double pick = total * _random.NextFloat();
					for (int i = 0; i < choice.Alternatives.Count; i++)
					{
						var option = choice.Alternatives[i];
						if (_used + option.MinSize <= end)
						{
							pick -= choice.Weights[i];
							if (pick < 0)
							{
								return Expand(option, end);
							}
						}
					}
					return false;
				default:
					throw new ArgumentOutOfRangeException(nameof(node));
			}
		}
	}
}

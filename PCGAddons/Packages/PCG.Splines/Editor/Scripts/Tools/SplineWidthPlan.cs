using System;
using System.Collections.Generic;
using System.Threading;
using PCG.Attributes;
using PCG.Exec;
using Unity.Mathematics;

namespace PCG.Splines.Tools
{
	internal sealed class SplineWidthPlan
	{
		private const int BlockSize = 256;

		private readonly string _address;
		private readonly string _selector;
		private readonly string _widthName;
		private readonly float _fallback;
		private readonly SplineMissingWidth _missing;
		private readonly CancellationToken _ct;
		private readonly Func<IPcgAttributeColumn, int, int> _lookup;
		private readonly float[] _tableWidths;
		private readonly IPcgAttributeColumn[] _columns;
		private readonly List<(int Element, int Start)> _blocks = new();

		public readonly float[][] Widths;
		public readonly bool[][] Unmatched;
		public int BlockCount => _blocks.Count;

		public SplineWidthPlan(PcgNodeExecutor owner, string address, PcgAttributeSet[] sources, SplineWidthMode mode,
			PcgAttributeSet table, string selector, string key, string widthName, float fallback, SplineMissingWidth missing,
			CancellationToken ct)
		{
			_address = address;
			_selector = selector;
			_widthName = widthName;
			_fallback = fallback;
			_missing = missing;
			_ct = ct;
			PcgAttributeType keyType = default;
			if (mode == SplineWidthMode.Table)
			{
				keyType = Column(table, key, "Table", 0).Type;
				var numeric = Column(table, widthName, "Table", 0);
				CheckNumeric(numeric, "Table", 0);
				_tableWidths = new float[table.Count];
				for (int i = 0; i < table.Count; i++)
				{
					ct.ThrowIfCancellationRequested();
					_tableWidths[i] = Read(numeric, "Table", 0, i);
				}

				try
				{
					_lookup = owner.IndexUniqueRows(table, key, ct);
				}
				catch (ArgumentException error)
				{
					throw new ArgumentException($"{address} Table element 0. {error.Message}", error);
				}
			}

			_columns = new IPcgAttributeColumn[sources.Length];
			Widths = new float[sources.Length][];
			Unmatched = new bool[sources.Length][];
			for (int i = 0; i < sources.Length; i++)
			{
				ct.ThrowIfCancellationRequested();
				int count = sources[i].Count;
				Widths[i] = new float[count];
				Unmatched[i] = new bool[count];
				if (count == 0)
				{
					continue;
				}
				if (mode == SplineWidthMode.SplineAttribute)
				{
					_columns[i] = Column(sources[i], widthName, "Splines", i);
					CheckNumeric(_columns[i], "Splines", i);
				}
				else if (mode == SplineWidthMode.Table)
				{
					_columns[i] = Column(sources[i], selector, "Splines", i);
					if (_columns[i].Type != keyType)
					{
						throw new ArgumentException($"{address} Splines element {i}, row 0. Expected {keyType} for '{selector}'.");
					}
				}
				for (int row = 0; row < count; row += BlockSize)
				{
					_blocks.Add((i, row));
				}
			}
		}

		private IPcgAttributeColumn Column(PcgAttributeSet source, string name, string port, int element)
		{
			if (string.IsNullOrWhiteSpace(name) || !source.Columns.TryGetValue(name, out var column))
			{
				throw new ArgumentException($"{_address} {port} element {element}, row 0. Missing column '{name}'.");
			}
			return column;
		}

		private void CheckNumeric(IPcgAttributeColumn column, string port, int element)
		{
			if (column.Type != PcgAttributeType.Float && column.Type != PcgAttributeType.Int)
			{
				throw new ArgumentException($"{_address} {port} element {element}, row 0. Expected Float or Int for '{_widthName}'.");
			}
		}

		private float Read(IPcgAttributeColumn column, string port, int element, int row)
		{
			float width = column is PcgAttributeColumn<float> values ? values.Values[row] : ((PcgAttributeColumn<int>)column).Values[row];
			if (!math.isfinite(width) || width <= 0)
			{
				throw new ArgumentException($"{_address} {port} element {element}, row {row}. '{_widthName}' must be finite and positive.");
			}
			return width;
		}

		public void Resolve(int block)
		{
			_ct.ThrowIfCancellationRequested();
			var (element, start) = _blocks[block];
			var column = _columns[element];
			var widths = Widths[element];
			int end = math.min(start + BlockSize, widths.Length);
			for (int row = start; row < end; row++)
			{
				if (_lookup == null)
				{
					widths[row] = column == null ? _fallback : Read(column, "Splines", element, row);
					continue;
				}

				int match = _lookup(column, row);
				if (match >= 0)
				{
					widths[row] = _tableWidths[match];
				}
				else if (_missing == SplineMissingWidth.UseWidth)
				{
					widths[row] = _fallback;
					Unmatched[element][row] = true;
				}
				else
				{
					throw new ArgumentException($"{_address} Splines element {element}, row {row}. No table match for '{_selector}' value '{column.GetBoxed(row)}'.");
				}
			}
		}
	}
}

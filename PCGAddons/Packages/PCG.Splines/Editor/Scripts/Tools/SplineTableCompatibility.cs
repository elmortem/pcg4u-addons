using System;
using System.Collections.Generic;
using System.Threading;
using PCG.Attributes;
using PCG.Exec;

namespace PCG.Splines.Tools
{
	internal static class SplineTableCompatibility
	{
		public static Func<IPcgAttributeColumn, int, int> IndexUniqueRows(this PcgNodeExecutor executor,
			PcgAttributeSet table, string key, CancellationToken ct)
		{
			var column = table.Columns[key];
			var index = new Dictionary<object, int>(table.Count);
			for (int row = 0; row < table.Count; row++)
			{
				ct.ThrowIfCancellationRequested();
				object value = column.GetBoxed(row) ?? string.Empty;
				if (!index.TryAdd(value, row))
				{
					throw new ArgumentException($"Duplicate '{key}' at rows {index[value]} and {row}.");
				}
			}
			return (selector, row) =>
			{
				if (selector.Type != column.Type)
				{
					throw new ArgumentException($"Expected {column.Type} for '{key}', got {selector.Type}.");
				}
				return index.TryGetValue(selector.GetBoxed(row) ?? string.Empty, out int match) ? match : -1;
			};
		}
	}
}

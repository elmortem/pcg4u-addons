using System;
using System.Collections.Generic;
using System.Threading;
using PCG.Attributes;
using Unity.Mathematics;

namespace PCG.Splines.Tools
{
	internal sealed class PathInterval
	{
		public int Segment;
		public float Begin;
		public float End;
		public int StartIndex;
		private int _row;

		public static void Assign(string address, PcgAttributeSet table, List<PathSampling> paths, CancellationToken ct)
		{
			var names = new Dictionary<string, PathSampling>(StringComparer.Ordinal);
			foreach (var path in paths)
			{
				ct.ThrowIfCancellationRequested();
				if (!names.TryAdd(path.Name, path))
				{
					throw new ArgumentException($"{path.Context} Duplicate path '{path.Name}'. Supply unique names in Path Key.");
				}
				if (table == null)
				{
					path.Intervals.Add(new PathInterval { End = 1 });
				}
			}
			if (table == null)
			{
				return;
			}

			string port = address + " Intervals element 0";
			Check(table, port, "path", PcgAttributeType.String);
			Check(table, port, "segment", PcgAttributeType.Int);
			Check(table, port, "begin", PcgAttributeType.Float);
			Check(table, port, "end", PcgAttributeType.Float);
			for (int i = 0; i < table.Count; i++)
			{
				ct.ThrowIfCancellationRequested();
				string name = table.GetManaged<string>("path", i);
				if (string.IsNullOrWhiteSpace(name) || !names.TryGetValue(name, out var path))
				{
					throw new ArgumentException($"{port}, row {i}. Unknown path '{name}'.");
				}
				float begin = table.Get<float>("begin", i);
				float end = table.Get<float>("end", i);
				if (!math.isfinite(begin) || !math.isfinite(end) || begin < 0 || end > 1 || begin >= end)
				{
					throw new ArgumentException($"{port}, row {i}. Expected 0 <= begin < end <= 1.");
				}
				path.Intervals.Add(new PathInterval
				{
					Segment = table.Get<int>("segment", i),
					Begin = begin,
					End = end,
					_row = i
				});
			}
			foreach (var path in paths)
			{
				ct.ThrowIfCancellationRequested();
				var intervals = path.Intervals;
				intervals.Sort((a, b) => a.Begin.CompareTo(b.Begin));
				float expected = 0;
				var ids = new HashSet<int>();
				foreach (var interval in intervals)
				{
					ct.ThrowIfCancellationRequested();
					if (!ids.Add(interval.Segment))
					{
						throw new ArgumentException($"{port}, row {interval._row}. Duplicate segment {interval.Segment} for '{path.Name}'.");
					}
					if (interval.Begin != expected)
					{
						throw new ArgumentException($"{port}, row {interval._row}. Expected begin = {expected} for '{path.Name}'.");
					}
					expected = interval.End;
				}
				if (expected != 1)
				{
					throw new ArgumentException($"{port}. Intervals must cover [0, 1] for '{path.Name}'.");
				}
			}
		}

		private static void Check(PcgAttributeSet table, string port, string key, PcgAttributeType type)
		{
			if (!table.TryGetColumnType(key, out var actual) || actual != type)
			{
				throw new ArgumentException($"{port}, row 0. Supply {type} column '{key}'.");
			}
		}
	}
}

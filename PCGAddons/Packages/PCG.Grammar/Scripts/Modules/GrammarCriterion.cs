using System;
using PCG.Attributes;
using PCG.Points;

namespace PCG.Grammar
{
	[Serializable]
	public sealed class GrammarCriterion
	{
		public string Key = "frontage";
		public GrammarComparison Comparator;
		public float A = 1;
		public float B = 1;
		public int GrammarIndex;

		public bool Matches(PcgPointCloud cloud, int row)
		{
			double value;
			if (Key == "$length")
			{
				var bounds = PcgBoundsOps.Read(cloud, row);
				value = Math.Abs(2 * bounds.Extents.x * cloud.GetScale3(row).x);
			}
			else if (!string.IsNullOrEmpty(Key) && cloud.Attributes.Columns.TryGetValue(Key, out var column))
			{
				value = column switch
				{
					PcgAttributeColumn<bool> flags => flags.Values[row] ? 1 : 0,
					PcgAttributeColumn<int> indices => indices.Values[row],
					PcgAttributeColumn<float> numbers => numbers.Values[row],
					_ => double.NaN
				};
			}
			else
			{
				return false;
			}

			if (!double.IsFinite(value))
			{
				return false;
			}
			return Comparator switch
			{
				GrammarComparison.Equal => value == A,
				GrammarComparison.NotEqual => value != A,
				GrammarComparison.Less => value < A,
				GrammarComparison.LessOrEqual => value <= A,
				GrammarComparison.Greater => value > A,
				GrammarComparison.GreaterOrEqual => value >= A,
				GrammarComparison.Range => value >= A && value <= B,
				_ => false
			};
		}
	}
}

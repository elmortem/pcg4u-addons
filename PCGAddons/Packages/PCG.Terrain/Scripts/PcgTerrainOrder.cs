using System;

namespace PCG.Terrain
{
	public readonly struct PcgTerrainOrder : IComparable<PcgTerrainOrder>
	{
		public readonly int Stage;
		public readonly int Priority;
		public readonly string Id;

		public PcgTerrainOrder(int stage, int priority, string id)
		{
			if (string.IsNullOrWhiteSpace(id))
			{
				throw new ArgumentException("Specify a layer identifier.", nameof(id));
			}
			Stage = stage;
			Priority = priority;
			Id = id;
		}

		public int CompareTo(PcgTerrainOrder other)
		{
			int stage = Stage.CompareTo(other.Stage);
			if (stage != 0)
			{
				return stage;
			}
			int priority = Priority.CompareTo(other.Priority);
			return priority != 0 ? priority : string.CompareOrdinal(Id, other.Id);
		}
	}
}

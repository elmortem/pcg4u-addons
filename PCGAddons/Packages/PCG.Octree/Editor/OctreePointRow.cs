using PCG.Collections;
using Unity.Mathematics;

namespace PCG.Octree
{
	internal readonly struct OctreePointRow
	{
		public readonly PcgElement Origin;
		public readonly int Row;
		public readonly float3 Position;
		public readonly float Radius;

		public OctreePointRow(PcgElement origin, int row, float3 position, float radius)
		{
			Origin = origin;
			Row = row;
			Position = position;
			Radius = radius;
		}
	}
}

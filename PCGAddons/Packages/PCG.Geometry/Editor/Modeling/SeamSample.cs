using System.Collections.Generic;
using Unity.Mathematics;

namespace PCG.Geometry
{
	internal readonly struct SeamSample
	{
		public readonly double3 Center;
		public readonly double2 Direction;
		public readonly double Distance;

		public SeamSample(double3 center, double2 direction, double distance)
		{
			Center = center;
			Direction = direction;
			Distance = distance;
		}

		public double2 At(double t) => Center.xz + Direction * t;

		public void Grid(SeamTile tile, double radius, List<double> cuts, GeometryWork work)
		{
			cuts.Clear();
			cuts.Add(-radius);
			cuts.Add(radius);
			tile.Cuts(Center.xz, Direction, -radius, radius, cuts, work);
			cuts.Sort();
		}
	}
}

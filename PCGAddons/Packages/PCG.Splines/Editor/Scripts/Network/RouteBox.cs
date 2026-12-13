using System;
using PCG.Points;
using Unity.Mathematics;

namespace PCG.Splines
{
	internal readonly struct RouteBox
	{
		public readonly double3 Center;
		public readonly double3 Extents;
		public readonly double3x3 Axes;
		public readonly int Index;

		public RouteBox(double3 center, double3 extents, double3x3 axes, int index)
		{
			Center = center;
			Extents = extents;
			Axes = axes;
			Index = index;
		}

		public double3 HalfBounds => math.abs(Axes.c0) * Extents.x + math.abs(Axes.c1) * Extents.y + math.abs(Axes.c2) * Extents.z;

		public static RouteBox Read(PcgPointCloud cloud, int row, int index)
		{
			var point = cloud[row];
			var scales = cloud.Attributes.GetColumn<float3>(PcgPointAttributes.Scale3);
			var scale = point.Scale * (scales != null ? scales.Values[row] : new float3(1));
			var bounds = PcgBoundsOps.Read(cloud, row);
			var rotation = math.normalize(point.Rotation);
			var center = point.Position + math.mul(rotation, bounds.Center * scale);
			var extent = math.abs(bounds.Extents * scale);
			if (!math.all(math.isfinite(center)) || !math.all(math.isfinite(extent)) || math.any(bounds.Extents < 0))
			{
				throw new ArgumentException($"Invalid point, orientation or bounds on obstacle {index}.");
			}
			var axes = new float3x3(rotation);
			return new RouteBox(center, extent, new double3x3(axes.c0, axes.c1, axes.c2), index);
		}

		private double Project(double3 axis)
		{
			return math.abs(math.dot(Axes.c0, axis)) * Extents.x
				+ math.abs(math.dot(Axes.c1, axis)) * Extents.y
				+ math.abs(math.dot(Axes.c2, axis)) * Extents.z;
		}

		public double Separation(in RouteBox other)
		{
			var delta = other.Center - Center;
			double gap = math.cmax(math.abs(delta) - HalfBounds - other.HalfBounds);
			for (int i = 0; i < 3; i++)
			{
				var axis = Axes[i];
				gap = math.max(gap, math.abs(math.dot(delta, axis)) - Extents[i] - other.Project(axis));
				var normal = other.Axes[i];
				gap = math.max(gap, math.abs(math.dot(delta, normal)) - other.Extents[i] - Project(normal));
				for (int j = 0; j < 3; j++)
				{
					var cross = math.cross(axis, other.Axes[j]);
					double length = math.length(cross);
					if (length > 1e-10)
					{
						cross /= length;
						gap = math.max(gap, math.abs(math.dot(delta, cross)) - Project(cross) - other.Project(cross));
					}
				}
			}
			return gap;
		}
	}
}

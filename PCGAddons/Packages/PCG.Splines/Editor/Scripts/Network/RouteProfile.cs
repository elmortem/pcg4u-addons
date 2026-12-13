using System;
using Unity.Mathematics;

namespace PCG.Splines
{
	internal sealed class RouteProfile
	{
		public double3 Pivot;
		public double3 Extents;
		public double Step;
		public double Turn;
		public double Precision;
		public double Radius;
		public double Grade;
		public int Origin;
		public int Required;
		public double JoinTolerance;
		public string Start;
		public string End;

		public void Validate(float3 size, float3 margin)
		{
			if (!math.all(math.isfinite(size)) || math.any(size <= 0) || !math.all(math.isfinite(margin))
				|| math.any(margin < 0) || !math.all(math.isfinite(Pivot)))
			{
				throw new ArgumentException("Supply a positive Size, nonnegative Margin and finite Pivot.");
			}
			Extents = (double3)size * 0.5 + (double3)margin;
			if (!(Step > 0 && Precision > 0 && Turn > 0 && Turn <= math.PI && Grade >= 0 && Radius >= 0
				&& Required >= 0 && JoinTolerance >= 0 && math.isfinite(Step + Precision + Grade + Radius + JoinTolerance)))
			{
				throw new ArgumentException("Check Max Step, Max Turn Deg (0–180], Precision, Max Grade, Min Radius, Required Exits and Join Tolerance.");
			}
			if (Required > 0 && (string.IsNullOrWhiteSpace(Start) || string.IsNullOrWhiteSpace(End)))
			{
				throw new ArgumentException("Specify both vertex keys for a network check.");
			}
		}

		public RouteBox Pose(double3 point, double3 tangent)
		{
			var z = math.normalizesafe(tangent, new double3(0, 0, 1));
			var x = math.normalizesafe(new double3(z.z, 0, -z.x), new double3(1, 0, 0));
			var axes = new double3x3(x, math.cross(z, x), z);
			return new RouteBox(point + math.mul(axes, Pivot), Extents, axes, -1);
		}
	}
}

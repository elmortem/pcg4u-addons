using Unity.Mathematics;
using UnityEngine.Splines;

namespace PCG.Splines
{
	internal readonly struct RouteArc
	{
		public readonly double3 A;
		public readonly double3 B;
		public readonly double3 C;
		public readonly double3 D;

		public RouteArc(BezierCurve curve) : this(curve.P0, curve.P1, curve.P2, curve.P3)
		{
		}

		private RouteArc(double3 a, double3 b, double3 c, double3 d)
		{
			A = a;
			B = b;
			C = c;
			D = d;
		}

		public double3 StartDirection => B.Equals(A) ? C.Equals(A) ? D - A : C - A : B - A;
		public double3 EndDirection => D.Equals(C) ? D.Equals(B) ? D - A : D - B : D - C;
		public double UpperLength => math.distance(A, B) + math.distance(B, C) + math.distance(C, D);
		public double Length => (UpperLength + math.distance(A, D)) * 0.5;

		public void Divide(out RouteArc left, out RouteArc right)
		{
			var ab = (A + B) * 0.5;
			var bc = (B + C) * 0.5;
			var cd = (C + D) * 0.5;
			var first = (ab + bc) * 0.5;
			var second = (bc + cd) * 0.5;
			var middle = (first + second) * 0.5;
			left = new RouteArc(A, ab, first, middle);
			right = new RouteArc(middle, second, cd, D);
		}

		public double RotationBound(double3 forward)
		{
			return math.max(AngleBound(forward, B - A), math.max(AngleBound(forward, C - B), AngleBound(forward, D - C)));
		}

		private static double AngleBound(double3 forward, double3 direction)
		{
			if (math.lengthsq(direction) == 0)
			{
				return 0;
			}
			double projection = math.dot(forward.xz, direction.xz);
			if (projection <= 0 || math.dot(forward, direction) <= 0)
			{
				return math.PI;
			}
			double yaw = math.atan2(math.abs(Cross(forward.xz, direction.xz)), projection);
			double angle = math.atan2(math.length(math.cross(forward, direction)), math.dot(forward, direction));
			return 2 * math.max(yaw, angle);
		}

		private static double Cross(double2 a, double2 b) => a.x * b.y - a.y * b.x;

		public bool Certified(RouteProfile profile, double3 forward)
		{
			var heading = math.normalizesafe(forward.xz);
			var a = 3 * (B - A);
			var b = 3 * (C - B);
			var c = 3 * (D - C);
			double first = math.dot(heading, a.xz);
			double middle = math.dot(heading, b.xz);
			double last = math.dot(heading, c.xz);
			if (profile.Grade > 0 && (math.abs(a.y) > profile.Grade * first || math.abs(b.y) > profile.Grade * middle
				|| math.abs(c.y) > profile.Grade * last))
			{
				return false;
			}
			if (profile.Radius == 0)
			{
				return true;
			}

			double speed = math.max(0, math.min(first, math.min(middle, last)));
			var u = 2 * (b.xz - a.xz);
			var v = 2 * (c.xz - b.xz);
			double worst = math.max(MaxCross(a.xz, u, v), math.max(MaxCross(b.xz, u, v), MaxCross(c.xz, u, v)));
			return worst * profile.Radius <= speed * speed * speed;
		}

		private static double MaxCross(double2 d, double2 u, double2 v)
		{
			return math.max(math.abs(Cross(d, u)), math.abs(Cross(d, v)));
		}

		public double Radius(bool end)
		{
			var velocity = end ? 3 * (D - C) : 3 * (B - A);
			var acceleration = end ? 6 * (D - C - (C - B)) : 6 * (C - B - (B - A));
			double speed = math.length(velocity.xz);
			double area = math.abs(Cross(velocity.xz, acceleration.xz));
			if (speed == 0 && Cross(acceleration.xz, D.xz - A.xz) != 0)
			{
				return 0;
			}
			return area == 0 ? double.PositiveInfinity : speed * speed * speed / area;
		}
	}
}

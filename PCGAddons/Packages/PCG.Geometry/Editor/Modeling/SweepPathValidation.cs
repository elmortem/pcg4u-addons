using System;
using Unity.Mathematics;
using UnityEngine;

namespace PCG.Geometry
{
	internal static class SweepPathValidation
	{
		public static void Check(Vector3[] positions, bool closed, GeometryWork work)
		{
			int count = closed ? positions.Length : positions.Length - 1;
			var min = positions[0];
			var max = positions[0];
			foreach (var point in positions)
			{
				work.Step();
				min = Vector3.Min(min, point);
				max = Vector3.Max(max, point);
			}
			var span = max - min;
			int axis = span.x >= span.y ? 0 : 1;
			if (span.z > span[axis])
			{
				axis = 2;
			}
			var starts = new float[count];
			var order = new int[count];
			for (int i = 0; i < count; i++)
			{
				work.Step();
				starts[i] = Math.Min(positions[i][axis], positions[(i + 1) % positions.Length][axis]);
				order[i] = i;
			}
			work.Checkpoint();
			Array.Sort(starts, order);
			work.Checkpoint();
			for (int i = 0; i < count; i++)
			{
				work.Step();
				int edge = order[i];
				var a = positions[edge];
				var b = positions[(edge + 1) % positions.Length];
				var low = Vector3.Min(a, b);
				var high = Vector3.Max(a, b);
				for (int j = i + 1; j < count && starts[j] <= high[axis]; j++)
				{
					work.Step();
					int other = order[j];
					int delta = Math.Abs(edge - other);
					if (delta == 1 || closed && delta == count - 1)
					{
						continue;
					}
					var c = positions[other];
					var d = positions[(other + 1) % positions.Length];
					if (low.x > Math.Max(c.x, d.x) || high.x < Math.Min(c.x, d.x)
						|| low.y > Math.Max(c.y, d.y) || high.y < Math.Min(c.y, d.y)
						|| low.z > Math.Max(c.z, d.z) || high.z < Math.Min(c.z, d.z))
					{
						continue;
					}
					if (Intersects(a, b, c, d))
					{
						throw new ArgumentException("The sweep path intersects itself. Separate the segments or close the path explicitly.");
					}
				}
			}
		}

		private static bool Intersects(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
		{
			var u = Difference(b, a);
			var v = Difference(d, c);
			var w = Difference(a, c);
			double uu = math.dot(u, u);
			double vv = math.dot(v, v);
			double uv = math.dot(u, v);
			double uw = math.dot(u, w);
			double vw = math.dot(v, w);
			double divisor = uu * vv - uv * uv;
			double s = divisor > 1e-15 * uu * vv ? math.clamp((uv * vw - uw * vv) / divisor, 0.0, 1.0) : 0.0;
			double t = (uv * s + vw) / vv;
			if (t < 0 || t > 1)
			{
				t = math.clamp(t, 0.0, 1.0);
				s = math.clamp((uv * t - uw) / uu, 0.0, 1.0);
			}
			return math.lengthsq(w + u * s - v * t) <= 1e-18;
		}

		private static double3 Difference(Vector3 a, Vector3 b)
		{
			return new double3((double)a.x - b.x, (double)a.y - b.y, (double)a.z - b.z);
		}
	}
}

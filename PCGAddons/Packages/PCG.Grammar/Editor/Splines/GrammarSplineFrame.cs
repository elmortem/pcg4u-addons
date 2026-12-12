using System.Threading;
using PCG.Attributes;
using PCG.Points;
using PCG.Splines;
using PCG.Utilities;
using Unity.Mathematics;

namespace PCG.Grammar.Editors
{
	public static class GrammarSplineFrame
	{
		public static PointData Point(float3 center, float3 delta, float3 up, GrammarAxis axis)
		{
			var tangent = math.normalizesafe(delta, new float3(1f, 0f, 0f));
			var fallback = math.abs(tangent.y) < 0.9f ? math.up() : new float3(0f, 0f, 1f);
			var normal = math.normalizesafe(up - tangent * math.dot(up, tangent), fallback);
			var rotation = quaternion.LookRotationSafe(tangent, normal);
			if (axis == GrammarAxis.X)
			{
				rotation = math.mul(rotation, quaternion.RotateY(-math.PI / 2f));
			}
			else if (axis == GrammarAxis.Y)
			{
				rotation = math.mul(rotation, quaternion.RotateX(math.PI / 2f));
			}
			AngleUtility.FromQuaternion(rotation, out var n, out var angle);
			return new PointData { Position = center, Normal = n, Angle = angle, Scale = 1f, Density = 1f };
		}

		public static float Angle(float3 a, float3 b)
		{
			float3 from = math.normalizesafe(a);
			float3 to = math.normalizesafe(b, from);
			return math.degrees(math.acos(math.clamp(math.dot(from, to), -1f, 1f)));
		}

		public static PcgPointCloud Segments(SplineSnapshot path, PcgAttributeSet attributes, int row,
			int splineIndex, float height, float depth, CancellationToken ct, float[] widths = null)
		{
			var output = new PcgPointCloud(path.CurveCount);
			var knots = path.Knots;
			var deltas = new float3[path.CurveCount];
			double area = 0;
			for (int i = 0; i < path.CurveCount; i++)
			{
				ct.ThrowIfCancellationRequested();
				var a = knots[i].Position;
				var b = knots[(i + 1) % knots.Length].Position;
				deltas[i] = b - a;
				area += (double)a.x * b.z - (double)b.x * a.z;
			}
			for (int i = 0; i < path.CurveCount; i++)
			{
				ct.ThrowIfCancellationRequested();
				float length = math.length(deltas[i]);
				if (length <= 1e-6f || !math.isfinite(length))
				{
					continue;
				}
				var start = knots[i];
				var end = knots[(i + 1) % knots.Length];
				var up = math.mul(math.slerp(start.Rotation, end.Rotation, 0.5f), math.up());
				int previous = i > 0 ? i - 1 : path.Closed ? deltas.Length - 1 : -1;
				int next = i + 1 < deltas.Length ? i + 1 : path.Closed ? 0 : -1;
				int index = output.Count;
				output.Points.Add(Point((start.Position + end.Position) * 0.5f, deltas[i], up, GrammarAxis.X));
				var data = output.Attributes;
				data.AppendRow(attributes, row);
				data.Set(PcgPointAttributes.BoundsExtents, index, new float3(length, math.abs(height), math.abs(depth)) * 0.5f);
				data.Set(PcgPointAttributes.BoundsCenter, index, float3.zero);
				data.Set(PcgPointAttributes.Scale3, index, new float3(1f));
				data.Set(SplineAttributes.SplineIndex, index, splineIndex);
				data.Set("segmentIndex", index, i);
				data.Set("prevSegment", index, previous);
				data.Set("nextSegment", index, next);
				data.Set("angleStart", index, previous < 0 ? 0f : Angle(deltas[previous], deltas[i]));
				data.Set("angleEnd", index, next < 0 ? 0f : Angle(deltas[i], deltas[next]));
				data.Set("bendStart", index, previous < 0 ? 0f : Bend(deltas[previous], deltas[i], up));
				data.Set("bendEnd", index, next < 0 ? 0f : Bend(deltas[i], deltas[next], up));
				if (widths != null)
				{
					data.Set(SplineWidthUtility.DataKey, index, widths[i]);
				}
				data.Set("clockwise", index, path.Closed && area < 0);
				var curve = path.Curves[i];
				data.Set("tangentStart", index, math.normalizesafe(curve.P1 - curve.P0, deltas[i] / length));
				data.Set("tangentEnd", index, math.normalizesafe(curve.P3 - curve.P2, deltas[i] / length));
			}
			return output;
		}

		private static float Bend(float3 a, float3 b, float3 up)
		{
			return math.degrees(math.atan2(-math.dot(math.cross(a, b), up), math.dot(a, b)));
		}
	}
}

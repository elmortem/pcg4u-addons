using System;
using PCG.Points;
using Unity.Mathematics;
using UnityEngine;

namespace PCG.Geometry
{
	internal sealed class SweepTransport
	{
		public readonly Vector3[] Positions;
		public readonly Vector3[] Directions;
		public readonly double[] Distance;
		public readonly Vector3[] X;
		public readonly Vector3[] Y;

		public SweepTransport(PcgPointCloud path, Vector3 up, bool closed, bool miter, bool pointScale,
			float roll, float twist, GeometryWork work)
		{
			if (!math.isfinite(roll) || !math.isfinite(twist) || closed && twist % 360f != 0f)
			{
				throw new ArgumentException("Use finite rotation angles. A closed path requires a whole number of turns.");
			}
			int count = path.Count;
			int segments = closed ? count : count - 1;
			Positions = new Vector3[count];
			Directions = new Vector3[segments];
			Distance = new double[segments + 1];
			X = new Vector3[count];
			Y = new Vector3[count];
			var tangents = new Vector3[count];
			var scale3 = pointScale ? path.Attributes.GetColumn<float3>(PcgPointAttributes.Scale3) : null;
			for (int i = 0; i < segments; i++)
			{
				work.Step();
				Vector3 a = path[i].Position;
				Vector3 b = path[(i + 1) % count].Position;
				Positions[i] = a;
				float length = (b - a).magnitude;
				if (!math.isfinite(length) || length <= 1e-6f)
				{
					throw new ArgumentException("Use finite path points and omit zero length segments, including the closing segment.");
				}
				Distance[i + 1] = Distance[i] + length;
				Directions[i] = (b - a) / length;
			}
			Positions[count - 1] = path[count - 1].Position;
			for (int i = 0; i < count; i++)
			{
				work.Step();
				Vector3 before = Directions[i > 0 ? i - 1 : closed ? segments - 1 : 0];
				Vector3 after = Directions[Math.Min(i, segments - 1)];
				tangents[i] = Unit(before + after, "The path reverses direction. Add more points at the turn.");
			}
			SweepPathValidation.Check(Positions, closed, work);

			var first = Unit(Vector3.Cross(up, tangents[0]), "The initial up direction must not be parallel to the path.");
			X[0] = first;
			for (int i = 1; i < count; i++)
			{
				work.Step();
				X[i] = Across(X[i - 1], tangents[i - 1], Directions[i - 1], tangents[i]);
			}
			double rotation = twist * (Math.PI / 180.0);
			if (closed)
			{
				var back = Across(X[count - 1], tangents[count - 1], Directions[segments - 1], tangents[0]);
				rotation += Math.Atan2(Vector3.Dot(Vector3.Cross(back, first), tangents[0]), Vector3.Dot(back, first));
			}

			for (int i = 0; i < count; i++)
			{
				work.Step();
				if (i < segments && Math.Abs(rotation) * (Distance[i + 1] - Distance[i]) >= Math.PI * Distance[segments])
				{
					throw new ArgumentException("Each segment must twist by less than half a turn. Add more points.");
				}
				double angle = (roll % 360f) * (Math.PI / 180.0) + rotation * Distance[i] / Distance[segments];
				var axis = tangents[i];
				var right = X[i] * (float)Math.Cos(angle) + Vector3.Cross(axis, X[i]) * (float)Math.Sin(angle);
				var vertical = Vector3.Cross(axis, right);
				if (miter && (closed || i > 0 && i + 1 < count))
				{
					var outgoing = Directions[i];
					float cosine = Vector3.Dot(axis, outgoing);
					var cross = outgoing - axis * cosine;
					if (cross.sqrMagnitude > 1e-12f)
					{
						var turn = cross / cross.magnitude;
						right += turn * ((1f / cosine - 1f) * Vector3.Dot(turn, right));
						vertical += turn * ((1f / cosine - 1f) * Vector3.Dot(turn, vertical));
					}
				}
				if (pointScale)
				{
					var scale = (scale3 == null ? new float3(1f) : scale3.Values[i]) * path[i].Scale;
					if (!math.all(math.isfinite(scale.xy)) || math.any(scale.xy <= 0))
					{
						throw new ArgumentException("Use positive finite widths and heights along the path.");
					}
					right *= scale.x;
					vertical *= scale.y;
				}
				X[i] = right;
				Y[i] = vertical;
			}
		}

		private static Vector3 Across(Vector3 right, Vector3 from, Vector3 direction, Vector3 to)
		{
			var along = right - (from + direction) * (Vector3.Dot(right, direction) / (1f + Vector3.Dot(from, direction)));
			var next = along - (direction + to) * (Vector3.Dot(along, to) / (1f + Vector3.Dot(direction, to)));
			return Unit(next - to * Vector3.Dot(next, to), "Cannot transport a section through this turn.");
		}

		private static Vector3 Unit(Vector3 v, string error)
		{
			if (!math.isfinite(v.sqrMagnitude) || v.sqrMagnitude < 1e-10f)
			{
				throw new ArgumentException(error);
			}
			return v / v.magnitude;
		}
	}
}

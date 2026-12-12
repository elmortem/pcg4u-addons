using System;
using System.Collections.Generic;
using PCG.Sweep;
using Unity.Mathematics;
using UnityEngine;

namespace PCG.Geometry
{
	public static class SectionMath
	{
		private const float MinLength = 1e-6f;

		public static GeometrySection Build(SweepProfile source, IReadOnlyList<Vector2> outline, bool closed,
			Vector2 scale, float rotation, Vector2 offset, float station, float cut, int steps, GeometryWork work)
		{
			if (source != null)
			{
				closed = source.Closed;
				outline = Read(source, work);
			}
			if (!math.isfinite(station) || !math.isfinite(cut) || cut < 0f || scale.x == 0f || scale.y == 0f)
			{
				throw new ArgumentException("Use a finite station, nonnegative corner cut and nonzero scale.");
			}
			var section = new GeometrySection { Station = station, Closed = closed };
			if (outline.Count == 0)
			{
				return section;
			}
			float angle = rotation * math.PI / 180f;
			float c = math.cos(angle);
			float s = math.sin(angle);
			var transformed = new Vector2[outline.Count];
			for (int i = 0; i < outline.Count; i++)
			{
				work.Step();
				var p = Vector2.Scale(scale, outline[i]);
				transformed[i] = new Vector2(c * p.x - s * p.y, s * p.x + c * p.y) + offset;
			}

			var points = Clean(transformed, closed, work);
			if (cut > 0f)
			{
				if (steps < 1 || (steps + 1L) * (closed ? points.Length : points.Length - 2) + (closed ? 0 : 2) > GeometryWork.MaxProfilePoints)
				{
					throw new ArgumentException("Corner steps must be positive and the profile must fit the point budget.");
				}
				var corners = new List<Vector2>();
				for (int i = 0; i < points.Length; i++)
				{
					if (!closed && (i == 0 || i == points.Length - 1))
					{
						corners.Add(points[i]);
						continue;
					}
					var p = points[i];
					var left = points[(i + points.Length - 1) % points.Length] - p;
					var right = points[(i + 1) % points.Length] - p;
					if (cut * 2f >= math.min(left.magnitude, right.magnitude))
					{
						throw new ArgumentException("A corner cut must be smaller than half of each adjacent edge.");
					}
					var a = p + left * (cut / left.magnitude);
					var b = p + right * (cut / right.magnitude);
					for (int k = 0; k <= steps; k++)
					{
						work.Step();
						float t = (float)k / steps;
						corners.Add((1f - t) * (1f - t) * a + (2f * t * (1f - t)) * p + t * t * b);
					}
				}
				points = Clean(corners, closed, work);
			}
			section.Points = points;
			section.Attributes.EnsureCount(section.Count);
			return section;
		}

		public static SweepProfile Profile(GeometrySection section)
		{
			if (section.Count == 0)
			{
				return new SweepProfile
				{
					Points = Array.Empty<float2>(), Segments = Array.Empty<int>(), Us = Array.Empty<float>()
				};
			}
			var points = (Vector2[])section.Points.Clone();
			if (section.Closed)
			{
				Array.Reverse(points, 1, points.Length - 1);
			}
			var profile = SweepProfileBuilder.Build(ProfileShape.Custom, 1f, 1f, 3, points, section.Closed,
				message => throw new ArgumentException(message));
			int edges = section.Closed ? section.Count : section.Count - 1;
			if (profile.Segments.Length != edges * 2)
			{
				throw new ArgumentException("Sweep requires at least 0.0001 units between consecutive points.");
			}
			return profile;
		}

		public static Vector2[] Read(SweepProfile profile, GeometryWork work)
		{
			if (profile.Points.Length == 0)
			{
				return Array.Empty<Vector2>();
			}
			if (profile.Segments.Length % 2 != 0 || profile.Segments.Length > 2 * GeometryWork.MaxProfilePoints)
			{
				throw new ArgumentException("Use up to 4096 pairs of segment indices.");
			}
			float magnitude = 1f;
			var points = new List<Vector2>();
			for (int i = 0; i < profile.Segments.Length; i += 2)
			{
				work.Step();
				if ((uint)profile.Segments[i] >= profile.Points.Length || (uint)profile.Segments[i + 1] >= profile.Points.Length)
				{
					throw new ArgumentException("A profile segment references a missing point.");
				}
				Vector2 a = profile.Points[profile.Segments[i]];
				Vector2 b = profile.Points[profile.Segments[i + 1]];
				magnitude = math.max(magnitude, math.max(math.abs(a.x), math.abs(a.y)));
				if (i == 0)
				{
					points.Add(a);
				}
				else if (!Same(a, points[points.Count - 1]))
				{
					throw new ArgumentException("Profile segments must form a continuous path.");
				}
				points.Add(b);
			}
			if (profile.Closed && points.Count > 1)
			{
				float seam = (points[points.Count - 1] - points[0]).magnitude;
				if (!math.isfinite(seam) || seam > magnitude * MinLength)
				{
					throw new ArgumentException("The last profile segment must return to the first point.");
				}
				points.RemoveAt(points.Count - 1);
			}
			return Clean(points, profile.Closed, work);
		}

		public static Vector2[] Clean(IReadOnlyList<Vector2> input, bool closed, GeometryWork work)
		{
			var points = new List<Vector2>();
			foreach (var p in input)
			{
				work.Step();
				if (!math.isfinite(p.x) || !math.isfinite(p.y))
				{
					throw new ArgumentException("All profile coordinates must be finite.");
				}
				if (points.Count == 0 || !Same(points[points.Count - 1], p))
				{
					points.Add(p);
				}
			}
			if (closed && points.Count > 1 && Same(points[0], points[points.Count - 1]))
			{
				points.RemoveAt(points.Count - 1);
			}
			if (points.Count < (closed ? 3 : 2) || points.Count > GeometryWork.MaxProfilePoints)
			{
				throw new ArgumentException("Use 3 to 4096 points for a closed section or 2 to 4096 for an open section.");
			}
			var result = points.ToArray();
			double area = Validate(result, closed, work);
			if (closed && area < 0)
			{
				Array.Reverse(result, 1, result.Length - 1);
			}
			return result;
		}

		public static Vector2[] Inset(Vector2[] points, float distance, GeometryWork work)
		{
			if (distance == 0f)
			{
				return points;
			}
			int n = points.Length;
			var inset = new Vector2[n];
			for (int i = 0; i < n; i++)
			{
				work.Step();
				var before = points[i] - points[(i + n - 1) % n];
				var after = points[(i + 1) % n] - points[i];
				before /= before.magnitude;
				after /= after.magnitude;
				float divisor = 1f + Vector2.Dot(before, after);
				if (divisor < 1e-6f)
				{
					throw new ArgumentException("A profile corner is too sharp for this inset.");
				}
				var sum = before + after;
				inset[i] = points[i] + new Vector2(-sum.y, sum.x) * (distance / divisor);
			}
			for (int i = 0; i < n; i++)
			{
				int j = (i + 1) % n;
				if (Same(inset[i], inset[j]) || Vector2.Dot(points[j] - points[i], inset[j] - inset[i]) <= 0f)
				{
					throw new ArgumentException("The wall or bevel collapses an edge. Reduce its thickness.");
				}
			}
			if (Validate(inset, true, work) <= 0)
			{
				throw new ArgumentException("The wall or bevel collapses the profile.");
			}
			return inset;
		}

		private static bool Same(Vector2 a, Vector2 b)
		{
			return (a - b).sqrMagnitude <= MinLength * MinLength;
		}

		public static double Cross(Vector2 a, Vector2 b, Vector2 c)
		{
			return ((double)b.x - a.x) * ((double)c.y - a.y) - ((double)b.y - a.y) * ((double)c.x - a.x);
		}

		private static double Validate(Vector2[] points, bool closed, GeometryWork work)
		{
			int n = points.Length;
			int edges = closed ? n : n - 1;
			double area = 0;
			for (int i = 0; i < edges; i++)
			{
				var a = points[i];
				var b = points[(i + 1) % n];
				area += Cross(points[0], a, b);
				if (i != 0 || closed)
				{
					var previous = points[(i + n - 1) % n];
					if (Cross(previous, a, b) == 0 && Vector2.Dot(previous - a, b - a) > 0)
					{
						throw new ArgumentException("A profile edge reverses direction along the previous edge.");
					}
				}
				for (int j = i + 2; j < edges; j++)
				{
					work.Step();
					if (i == 0 && closed && j == n - 1)
					{
						continue;
					}
					var c = points[j];
					var d = points[(j + 1) % n];
					if (math.max(a.x, b.x) < math.min(c.x, d.x) || math.max(c.x, d.x) < math.min(a.x, b.x)
						|| math.max(a.y, b.y) < math.min(c.y, d.y) || math.max(c.y, d.y) < math.min(a.y, b.y))
					{
						continue;
					}
					if (Cross(a, b, c) * Cross(a, b, d) <= 0 && Cross(c, d, a) * Cross(c, d, b) <= 0)
					{
						throw new ArgumentException("The profile intersects itself.");
					}
				}
			}
			if (closed && Math.Abs(area) <= 1e-12)
			{
				throw new ArgumentException("A closed profile needs a positive area.");
			}
			return area;
		}
	}
}

using System;
using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;

namespace PCG.Geometry
{
	internal static class PanelCut
	{
		public static float Area(List<Vector2> polygon)
		{
			double sum = 0;
			for (int i = 2; i < polygon.Count; i++)
			{
				sum += SectionMath.Cross(polygon[0], polygon[i - 1], polygon[i]);
			}
			return (float)(0.5 * sum);
		}

		public static Vector2 Centroid(List<Vector2> polygon)
		{
			var sum = Vector2.zero;
			float weight = 0;
			for (int i = 2; i < polygon.Count; i++)
			{
				float w = (float)SectionMath.Cross(polygon[0], polygon[i - 1], polygon[i]);
				sum += w * (polygon[0] + polygon[i - 1] + polygon[i]);
				weight += w;
			}
			return sum / (3f * weight);
		}

		public static List<Vector2> Hull(List<Vector2> points, GeometryWork work)
		{
			points.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
			var hull = new List<Vector2>();
			for (int i = 0; i < points.Count; i++)
			{
				Add(points[i], 1);
			}
			int lower = hull.Count;
			for (int i = points.Count - 2; i >= 0; i--)
			{
				Add(points[i], lower);
			}
			hull.RemoveAt(hull.Count - 1);
			return hull;

			void Add(Vector2 p, int limit)
			{
				work.Step();
				while (hull.Count > limit && SectionMath.Cross(hull[hull.Count - 2], hull[hull.Count - 1], p) <= 1e-10)
				{
					hull.RemoveAt(hull.Count - 1);
				}
				hull.Add(p);
			}
		}

		public static List<Vector2> Clip(List<Vector2> polygon, Vector2 normal, float limit)
		{
			var result = new List<Vector2>();
			for (int i = 0; i < polygon.Count; i++)
			{
				var a = polygon[i];
				var b = polygon[(i + 1) % polygon.Count];
				float da = Vector2.Dot(a, normal) - limit;
				float db = Vector2.Dot(b, normal) - limit;
				if (da <= 0f)
				{
					Add(a);
				}
				if (da < 0f && db > 0f || da > 0f && db < 0f)
				{
					Add(a + (b - a) * (da / (da - db)));
				}
			}
			if (result.Count > 1 && (result[0] - result[result.Count - 1]).sqrMagnitude < 1e-12f)
			{
				result.RemoveAt(result.Count - 1);
			}
			for (int i = result.Count - 1; i >= 0 && result.Count > 2; i--)
			{
				int n = result.Count;
				if (SectionMath.Cross(result[(i + n - 1) % n], result[i], result[(i + 1) % n]) <= 1e-10)
				{
					result.RemoveAt(i);
				}
			}
			return result;

			void Add(Vector2 point)
			{
				if (result.Count == 0 || (result[result.Count - 1] - point).sqrMagnitude >= 1e-12f)
				{
					result.Add(point);
				}
			}
		}

		public static List<Vector2> Inset(List<Vector2> polygon, float distance, GeometryWork work)
		{
			if (distance == 0f)
			{
				return polygon;
			}
			var inside = polygon;
			for (int i = 0; i < polygon.Count && inside.Count >= 3; i++)
			{
				work.Step();
				var edge = polygon[(i + 1) % polygon.Count] - polygon[i];
				var normal = new Vector2(edge.y, -edge.x) / edge.magnitude;
				inside = Clip(inside, normal, Vector2.Dot(polygon[i], normal) - distance);
			}
			return inside;
		}

		public static (List<Vector2> First, List<Vector2> Second) Divide(List<Vector2> polygon, uint seed)
		{
			var min = polygon[0];
			var max = min;
			foreach (var p in polygon)
			{
				min = Vector2.Min(min, p);
				max = Vector2.Max(max, p);
			}
			bool vertical = max.x - min.x > (max.y - min.y) * (0.8f + seed % 5 * 0.1f);
			float shear = (seed % 2 == 0 ? 1f : -1f) * (0.035f + seed % 4 * 0.018f);
			var normal = vertical ? new Vector2(1f, shear) : new Vector2(shear, 1f);
			float low = float.PositiveInfinity;
			float high = float.NegativeInfinity;
			foreach (var p in polygon)
			{
				float dot = Vector2.Dot(p, normal);
				low = math.min(low, dot);
				high = math.max(high, dot);
			}
			float ratio = 0.24f + seed % 19 * 0.009f;
			float cut = math.lerp(low, high, seed % 2 == 0 ? ratio : 1f - ratio);
			return (Clip(polygon, normal, cut), Clip(polygon, -normal, -cut));
		}
	}
}

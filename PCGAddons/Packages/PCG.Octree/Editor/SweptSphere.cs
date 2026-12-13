using System;
using Unity.Mathematics;
using UnityEngine;

namespace PCG.Octree
{
	internal sealed class SweptSphere
	{
		public int Element;
		public int Row;
		public bool Fixed;
		public float3 Start;
		public float3 End;
		public float Radius;
		public double Priority;
		public IComparable[] Keys;
		public SweptSphere Blocker;

		public Bounds Bounds(float margin)
		{
			var center = Start * 0.5f + End * 0.5f;
			var half = math.max(math.abs(Start - center), math.abs(End - center)) + Radius + margin;
			var size = 2f * (half + 2e-7f * (math.abs(center) + half));
			if (!math.all(math.isfinite(size)))
			{
				throw new ArgumentException($"Bounds exceed the supported range at element {Element}, row {Row}.");
			}

			return new Bounds(center, size);
		}

		public static int Compare(SweptSphere left, SweptSphere right)
		{
			int order = right.Priority.CompareTo(left.Priority);
			for (int i = 0; order == 0 && i < left.Keys.Length; i++)
			{
				order = left.Keys[i] is string text
					? string.CompareOrdinal(text, (string)right.Keys[i])
					: left.Keys[i].CompareTo(right.Keys[i]);
			}

			if (order == 0)
			{
				order = left.Element.CompareTo(right.Element);
			}
			return order == 0 ? left.Row.CompareTo(right.Row) : order;
		}

		public double DistanceSquared(SweptSphere other, out double3 first, out double3 second)
		{
			double3 u = (double3)End - Start;
			double3 v = (double3)other.End - other.Start;
			double3 offset = (double3)Start - other.Start;
			double a = math.dot(u, u);
			double b = math.dot(u, v);
			double c = math.dot(v, v);
			double d = math.dot(u, offset);
			double e = math.dot(v, offset);
			var normal = math.cross(u, v);
			double determinant = math.lengthsq(normal);
			double s = determinant > 0 ? math.saturate(math.dot(math.cross(v, offset), normal) / determinant) : 0;
			double t = c > 0 ? (b * s + e) / c : 0;
			if (t <= 0 || t >= 1)
			{
				t = math.saturate(t);
				s = a > 0 ? math.saturate((b * t - d) / a) : 0;
			}

			first = Start + s * u;
			second = other.Start + t * v;
			return math.lengthsq(first - second);
		}
	}
}

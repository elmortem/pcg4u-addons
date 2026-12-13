using System;
using System.Collections.Generic;
using System.Threading;
using Unity.Mathematics;
using UnityEngine.Splines;

namespace PCG.Geometry.Examples
{
	public readonly struct StreetLine
	{
		public readonly float2[] Vertices;
		public readonly bool Closed;

		public StreetLine(float2[] vertices, bool closed)
		{
			Vertices = vertices;
			Closed = closed;
		}

		public StreetLine Simplify(CancellationToken ct = default)
		{
			const float tolerance = .025f;
			if (Vertices.Length < 4)
			{
				return this;
			}
			int n = Vertices.Length;
			var kept = new bool[n];
			kept[0] = true;
			if (!Closed)
			{
				kept[n - 1] = true;
			}
			var ranges = new Stack<(int Start, int End)>();
			ranges.Push((0, Closed ? n : n - 1));
			while (ranges.Count > 0)
			{
				ct.ThrowIfCancellationRequested();
				var (start, end) = ranges.Pop();
				var a = Vertices[start];
				var d = Vertices[end % n] - a;
				float inverse = 1 / math.max(math.lengthsq(d), 1e-12f);
				float limit = tolerance * tolerance;
				int split = -1;
				for (int i = start + 1; i < end; i++)
				{
					var relative = Vertices[i] - a;
					float t = math.saturate(math.dot(relative, d) * inverse);
					float error = math.lengthsq(relative - t * d);
					if (error > limit)
					{
						limit = error;
						split = i;
					}
				}
				if (split >= 0)
				{
					kept[split] = true;
					if (split - start > 1)
					{
						ranges.Push((start, split));
					}
					if (end - split > 1)
					{
						ranges.Push((split, end));
					}
				}
			}
			var result = new List<float2>(n);
			for (int i = 0; i < n; i++)
			{
				if (kept[i])
				{
					result.Add(Vertices[i]);
				}
			}
			if (result.Count == n || Closed && result.Count < 3)
			{
				return this;
			}
			return new StreetLine(result.ToArray(), Closed);
		}

		public static StreetLine Sample(Spline spline, float step)
		{
			if (!(step >= .25f && step <= 32))
			{
				throw new ArgumentException("Use a spline step from 0.25 to 32 m.");
			}
			var points = new List<float2>();
			for (int i = 0; i < spline.Count - (spline.Closed ? 0 : 1); i++)
			{
				var curve = spline.GetCurve(i);
				int steps = math.max(1, (int)math.ceil(spline.GetCurveLength(i) / step));
				if (steps > 8192 - points.Count)
				{
					throw new ArgumentException("Reduce the spline length or increase the sample step.");
				}
				for (int j = 0; j < steps; j++)
				{
					Add(CurveUtility.EvaluatePosition(curve, j / (float)steps).xz);
				}
			}
			if (!spline.Closed && spline.Count > 0)
			{
				Add(spline[spline.Count - 1].Position.xz);
			}
			return new StreetLine(points.ToArray(), spline.Closed);

			void Add(float2 p)
			{
				if (!math.all(math.isfinite(p)) || math.cmax(math.abs(p)) > 1e5f)
				{
					throw new ArgumentException("Use finite XZ coordinates within 100 km of the origin.");
				}
				if (points.Count == 0 || math.distancesq(points[points.Count - 1], p) > 1e-4f)
				{
					points.Add(p);
				}
			}
		}
	}
}

using System;
using System.Collections.Generic;
using PCG.Points;
using Unity.Mathematics;

namespace PCG.Geometry
{
	internal static class SeamRing
	{
		public static List<SeamSample> Build(PcgPointCloud ring, float4x4 world, SeamTile[] tiles,
			float step, float radius, GeometryWork work)
		{
			if (ring == null || ring.Count < 3)
			{
				throw new ArgumentException("Ring needs at least three ordered points.");
			}
			int n = ring.Count;
			var points = new double3[n];
			var lengths = new double[n];
			for (int i = 0; i < n; i++)
			{
				work.Step();
				points[i] = math.transform(world, ring[i].Position);
				if (!math.all(math.isfinite(points[i])))
				{
					throw new ArgumentException($"Ring point {i} is invalid.");
				}
			}
			double perimeter = 0;
			double area = 0;
			for (int i = 0; i < n; i++)
			{
				var a = points[i].xz;
				var b = points[(i + 1) % n].xz;
				lengths[i] = math.distance(a, b);
				if (lengths[i] < 1e-7)
				{
					throw new ArgumentException($"Empty ring edge {i}. Do not repeat the first point.");
				}
				perimeter += lengths[i];
				area += Cross(a - points[0].xz, b - points[0].xz);
				for (int j = 0; j + 1 < i; j++)
				{
					work.Step();
					if (i == n - 1 && j == 0)
					{
						continue;
					}
					var c = points[j].xz;
					var d = points[j + 1].xz;
					if (math.any(math.max(a, b) < math.min(c, d)) || math.any(math.max(c, d) < math.min(a, b)))
					{
						continue;
					}
					if (Cross(b - a, c - a) * Cross(b - a, d - a) <= 0 &&
						Cross(d - c, a - c) * Cross(d - c, b - c) <= 0)
					{
						throw new ArgumentException($"Ring edges {j} and {i} intersect.");
					}
				}
			}
			if (math.abs(area) <= 1e-12 || perimeter / step > GeometryWork.MaxVertices)
			{
				throw new ArgumentException("Check the ring area and increase Step for large rings.");
			}
			var samples = new List<SeamSample>();
			var cuts = new List<double>();
			var crossCuts = new List<double>();
			double stride = perimeter / math.ceil(perimeter / step);
			double start = 0;
			int next = 0;
			for (int i = 0; i < n; i++)
			{
				var a = points[i];
				var b = points[(i + 1) % n];
				var dir = (b.xz - a.xz) / lengths[i];
				var corner = dir + math.normalize(a.xz - points[(i + n - 1) % n].xz);
				if (math.lengthsq(corner) < 1e-12)
				{
					throw new ArgumentException($"Ring reverses at point {i}.");
				}
				cuts.Clear();
				cuts.Add(0);
				cuts.Add(lengths[i]);
				foreach (var tile in tiles)
				{
					tile.Cuts(a.xz, dir, 0, lengths[i], cuts, work);
				}
				cuts.Sort();
				int count = cuts.Count;
				for (int k = 1; k < count; k++)
				{
					cuts.Add((cuts[k - 1] + cuts[k]) / 2);
				}
				while (next * stride < start + lengths[i])
				{
					work.Step();
					cuts.Add(next++ * stride - start);
				}
				cuts.Sort();
				double last = -1;
				foreach (double t in cuts)
				{
					work.Step();
					if (t - last < 1e-7 || t >= lengths[i] - 1e-7)
					{
						continue;
					}
					last = t;
					var tangent = t == 0 ? math.normalize(corner) : dir;
					var outward = new double2(tangent.y, -tangent.x) * math.sign(area);
					var sample = new SeamSample(math.lerp(a, b, t / lengths[i]), outward, start + t);
					samples.Add(sample);
					GeometryWork.CheckSize(samples.Count, 0);
					foreach (var tile in tiles)
					{
						if (!tile.Contains(sample.Center.xz))
						{
							continue;
						}
						sample.Grid(tile, radius, crossCuts, work);
						for (int k = 1; k < crossCuts.Count; k++)
						{
							tile.TryCell(sample.At((crossCuts[k - 1] + crossCuts[k]) / 2), true, out _);
						}
					}
				}
				start += lengths[i];
			}
			return samples;
		}

		public static double Cross(double2 a, double2 b) => a.x * b.y - a.y * b.x;
	}
}

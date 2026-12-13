using System;
using System.Collections.Generic;

namespace PCG.Terrain
{
	public static class RoadProfile
	{
		public static void Smooth(List<TerrainBrush> path, int start, bool closed, float radius, PcgTerrainWork work, int end = -1)
		{
			if (start < 0 || start > path.Count)
			{
				throw new ArgumentOutOfRangeException(nameof(start));
			}
			if (end == -1)
			{
				end = path.Count;
			}
			if (end < start || end > path.Count)
			{
				throw new ArgumentOutOfRangeException(nameof(end));
			}
			if (!float.IsFinite(radius) || radius < 0)
			{
				throw new ArgumentOutOfRangeException(nameof(radius));
			}
			int count = end - start;
			if (count < 2 || radius == 0)
			{
				return;
			}
			var distance = new double[count + 1];
			var area = new double[count + 1];
			var moment = new double[count + 1];
			var heights = new float[count + 1];
			for (int i = 0; i < count; i++)
			{
				work.Step();
				var edge = path[start + i];
				double dx = (double)edge.B.x - edge.A.x;
				double dz = (double)edge.B.z - edge.A.z;
				double length = Math.Sqrt(dx * dx + dz * dz);
				distance[i + 1] = distance[i] + length;
				(area[i + 1], moment[i + 1]) = Integrate(i, length);
			}
			double total = distance[count];
			if (total <= .000001)
			{
				return;
			}
			heights[0] = path[start].A.y;
			for (int i = closed ? 0 : 1; i < count; i++)
			{
				work.Step();
				double x = distance[i];
				double r = Math.Min(radius, closed ? total * .5 : Math.Min(x, total - x));
				if (r < .000001)
				{
					heights[i] = path[start + i].A.y;
					continue;
				}
				var left = Primitive(x - r);
				var right = Primitive(x + r);
				double rise = moment[i] - left.moment - (x - r) * (area[i] - left.area);
				double fall = (x + r) * (right.area - area[i]) - (right.moment - moment[i]);
				heights[i] = (float)((rise + fall) / (r * r));
			}
			heights[count] = closed ? heights[0] : path[end - 1].B.y;
			for (int i = 0; i < count; i++)
			{
				work.Step();
				var edge = path[start + i];
				var a = edge.A;
				var b = edge.B;
				a.y = heights[i];
				b.y = heights[i + 1];
				path[start + i] = new TerrainBrush(a, b, edge.RadiusA, edge.RadiusB);
			}

			(double area, double moment) Integrate(int index, double length)
			{
				var edge = path[start + index];
				double span = distance[index + 1] - distance[index];
				double a = edge.A.y;
				double b = span > 0 ? a + (edge.B.y - a) * length / span : a;
				double strip = length * (a + b) / 2;
				return (area[index] + strip,
					moment[index] + distance[index] * strip + length * length * (a + 2 * b) / 6);
			}

			(double area, double moment) Primitive(double x)
			{
				int wrap = x < 0 ? -1 : x > total ? 1 : 0;
				x = Math.Clamp(x - wrap * total, 0, total);
				int index = Array.BinarySearch(distance, x);
				var value = index < 0 ? Integrate(~index - 1, x - distance[~index - 1]) : (area[index], moment[index]);
				double sum = value.Item1 + wrap * area[count];
				double offset = wrap < 0 ? -total * sum : wrap * total * value.Item1;
				return (sum, value.Item2 + wrap * moment[count] + offset);
			}
		}
	}
}

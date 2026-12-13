using Clipper2ZLib;
using Unity.Mathematics;

namespace PCG.Geometry.Examples
{
	internal static class StreetJunctions
	{
		public static void Connect(StreetPlan plan, Paths64 lines)
		{
			var paired = new bool[lines.Count];
			float radius = plan.Settings.Width * .5f;
			var vertices = new float2[lines.Count][];
			for (int i = 0; i < lines.Count; i++)
			{
				vertices[i] = StreetShape.Positions(lines[i]);
				paired[i] = lines[i][0] == lines[i][^1];
			}
			for (int i = 0; i < lines.Count; i++)
			{
				var a = vertices[i];
				int chosen = -1;
				int knotA = 0;
				int knotB = 0;
				float2 junction = default;
				float best = float.MaxValue;
				for (int j = i + 1; j < lines.Count; j++)
				{
					var b = vertices[j];
					for (int x = 1; x < a.Length; x++)
					{
						var min = math.min(a[x], a[x - 1]);
						var max = math.max(a[x], a[x - 1]);
						var da = a[x] - a[x - 1];
						for (int y = 1; y < b.Length; y++)
						{
							plan.Work.Step();
							if (math.any(math.min(b[y - 1], b[y]) > max) || math.any(math.max(b[y - 1], b[y]) < min))
							{
								continue;
							}
							var db = b[y] - b[y - 1];
							float determinant = Cross(da, db);
							if (math.abs(determinant) < .001f || math.abs(math.dot(math.normalizesafe(da), math.normalizesafe(db))) > .25f)
							{
								continue;
							}
							var r = b[y - 1] - a[x - 1];
							float u = Cross(r, db) / determinant;
							float v = Cross(r, da) / determinant;
							if (u < 0 || u >= 1 || v < 0 || v >= 1)
							{
								continue;
							}
							var p = a[x - 1] + u * da;
							float usable = math.min(math.min(u, 1 - u) * math.length(da), math.min(v, 1 - v) * math.length(db));
							if (radius >= 4 && usable > radius + 9 && plan.City.Clear(p, 8))
							{
								var minor = math.abs(da.x) < math.abs(da.y) ? da : db;
								plan.Surface.Priority(p, math.normalize(minor), radius);
							}
							if (paired[i] || paired[j] || !plan.City.Clear(p, 22) || usable < radius * 1.55f)
							{
								continue;
							}
							float score = math.abs(math.distance(a[0], p) - math.distance(b[0], p)) +
								math.abs(math.distance(a[^1], p) - math.distance(b[^1], p));
							if (score < best)
							{
								best = score;
								chosen = j;
								knotA = x;
								knotB = y;
								junction = p;
							}
						}
					}
				}
				if (chosen >= 0)
				{
					paired[i] = true;
					paired[chosen] = true;
					var b = vertices[chosen];
					lines[i] = Turn(a, knotA, b, knotB, junction, radius * 1.5f);
					lines[chosen] = Turn(b, knotB, a, knotA, junction, radius * 1.5f);
				}
			}
		}

		private static float Cross(float2 a, float2 b)
		{
			return a.x * b.y - a.y * b.x;
		}

		private static Path64 Turn(float2[] first, int start, float2[] second, int end, float2 center, float radius)
		{
			var result = new Path64();
			for (int i = 0; i < start; i++)
			{
				result.Add(StreetShape.Point(first[i]));
			}
			var a = center + radius * math.normalize(first[start - 1] - center);
			var b = center + radius * math.normalize(second[end] - center);
			for (int i = 0; i <= 12; i++)
			{
				float t = i / 12f;
				result.Add(StreetShape.Point(math.lerp(math.lerp(a, center, t), math.lerp(center, b, t), t)));
			}
			for (int i = end; i < second.Length; i++)
			{
				result.Add(StreetShape.Point(second[i]));
			}
			return result;
		}
	}
}

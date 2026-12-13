using System;
using Unity.Mathematics;
using UnityEngine;

namespace PCG.Geometry
{
	public static class RadialProfiles
	{
		public static GeometryMesh Build(int seed, int count, Vector3 center, float radius, float height, float spread,
			float droop, float variation, float scale, RadialBand[] bands, GeometryWork work)
		{
			work.Checkpoint();
			if (count < 0 || radius < 0 || height <= 0 || scale <= 0 || variation < 0 || variation >= 1
				|| !math.isfinite(center.sqrMagnitude + radius + height + spread + droop + variation + scale))
			{
				throw new ArgumentException("Check the path dimensions. Use positive height and scale, a nonnegative count and radius and variation from zero to below one.");
			}
			if (count == 0 || bands.Length == 0)
			{
				return new GeometryMesh();
			}
			long faces = 0;
			foreach (var band in bands)
			{
				work.Step();
				if (!(band.From >= 0 && band.From < band.To && band.To <= 1)
					|| band.Width <= 0 || band.TipWidth < 0 || band.Bulge < 0 || !math.isfinite(band.Width + band.TipWidth + band.Bulge)
					|| band.Steps < 1 || band.Steps > 256 || band.Sides != 0 && (band.Sides < 3 || band.Sides > 128)
					|| band.Surface < 0 || band.Variants < 0 || band.Surface > int.MaxValue - band.Variants)
				{
					throw new ArgumentException("Use a valid interval in [0,1], positive base width, nonnegative tip width and bulge, 1 to 256 steps, zero or 3 to 128 sides and nonnegative surfaces.");
				}
				int sides = Math.Max(1, band.Sides);
				faces += (long)count * sides * (2 * band.Steps - (band.TipWidth == 0 ? 1 : 0)
					+ (band.Caps && band.Sides > 0 ? band.TipWidth > 0 ? 2 : 1 : 0));
				GeometryWork.CheckSize(0, faces);
			}

			var draft = new GeometryDraft(work);
			for (int path = 0; path < count; path++)
			{
				work.Step();
				uint hash = math.hash(new int2(seed, path));
				var random = new Unity.Mathematics.Random(hash == 0 ? 1 : hash);
				float angle = random.NextFloat(0, 2 * Mathf.PI);
				var start = center + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * (scale * Mathf.Sqrt(random.NextFloat()) * radius);
				float size = scale * (1 + variation * random.NextFloat(-1, 1));
				float reach = scale * spread * (1 + variation * random.NextFloat(-1, 1));
				float heading = angle + variation * random.NextFloat(-Mathf.PI, Mathf.PI);
				float twist = variation * random.NextFloat(-2f, 2f);
				var direction = new Vector3(Mathf.Cos(heading), 0, Mathf.Sin(heading));
				var right = new Vector3(direction.z, 0, -direction.x);
				foreach (var band in bands)
				{
					var surface = (GeometrySurface)(band.Surface + random.NextInt(0, Math.Max(1, band.Variants)));
					var previous = Position(band.From);
					var axis = Axis(band.From);
					float r0 = .5f * size * band.Width;
					var offset = band.Sides == 0 ? StripDirection(band.From, axis) * r0 : Vector3.zero;
					for (int j = 1; j <= band.Steps; j++)
					{
						float t = (float)j / band.Steps;
						float t0 = (float)(j - 1) / band.Steps;
						float u = Mathf.Lerp(band.From, band.To, t);
						float r1 = .5f * size * ((1 - t) * band.Width + t * band.TipWidth + 4 * t * (1 - t) * band.Bulge);
						var next = Position(u);
						var nextAxis = Axis(u);
						if (band.Sides == 0)
						{
							var nextOffset = StripDirection(u, nextAxis) * r1;
							draft.Quad(previous - offset, previous + offset, next + nextOffset, next - nextOffset,
								0, 1, t0, t, surface);
							offset = nextOffset;
						}
						else
						{
							var p = previous + right * r0;
							var q = next + right * r1;
							for (int i = 1; i <= band.Sides; i++)
							{
								float x = (float)i / band.Sides;
								float x0 = (float)(i - 1) / band.Sides;
								float phase = i == band.Sides ? 0 : x * 2 * Mathf.PI;
								var lateral = right * Mathf.Cos(phase);
								float sine = Mathf.Sin(phase);
								var endP = previous + (lateral + axis * sine) * r0;
								var endQ = next + (lateral + nextAxis * sine) * r1;
								draft.Quad(p, endP, endQ, q, x0, x, t0, t, surface, true);
								if (band.Caps && j == 1)
								{
									draft.Face(previous, p, endP, new(.5f, .5f), Cap(x0), Cap(x), surface, false);
								}
								if (band.Caps && j == band.Steps && r1 > 0)
								{
									draft.Face(next, q, endQ, new(.5f, .5f), Cap(x0), Cap(x), surface, true);
								}
								p = endP;
								q = endQ;
							}
						}
						previous = next;
						axis = nextAxis;
						r0 = r1;
					}
				}
				Vector3 StripDirection(float u, Vector3 axis)
				{
					return right * Mathf.Cos(twist * u) + axis * Mathf.Sin(twist * u);
				}
				Vector3 Position(float u)
				{
					return start + direction * (reach * u * u) + Vector3.up * (size * u * (height - droop * u));
				}
				Vector3 Axis(float u)
				{
					return (direction * (size * (height - 2 * droop * u)) - Vector3.up * (2 * reach * u)).normalized;
				}
			}
			return draft.Finish();
		}

		private static Vector2 Cap(float t)
		{
			return .5f * new Vector2(1 + Mathf.Cos(t * 2 * Mathf.PI), 1 + Mathf.Sin(t * 2 * Mathf.PI));
		}
	}
}

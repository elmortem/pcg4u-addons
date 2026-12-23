using System;
using System.Collections.Generic;
using Unity.Mathematics;

namespace PCG.Terrain
{
	public sealed class TerrainStampField : TerrainField
	{
		public IReadOnlyList<TerrainBrush> Brushes;
		public int Resolution;
		public float Radius;
		public float Reach;
		public float[] Profile;
		public float Height;
		public bool ScaleHeight;
		public float Irregularity;
		public float Lobes;
		public int Seed;
		public float Blend;
		public float Lift;
		public bool Add;

		public float Extent => Radius * Reach * (1 + Irregularity);

		public void Validate()
		{
			if (!(Radius > 0) || !float.IsFinite(Radius) || !(Reach > 0) || !float.IsFinite(Reach))
			{
				throw new ArgumentException("Use a positive Radius and a profile that ends after position zero.");
			}
			if (!(Irregularity >= 0 && Irregularity < 1) || !(Lobes >= 0) || !(Blend >= 0 && Blend <= 1))
			{
				throw new ArgumentException("Use an Irregularity from zero to below one, nonnegative Lobes and a Blend from zero to one.");
			}
			if (!float.IsFinite(Height) || !float.IsFinite(Lift))
			{
				throw new ArgumentException("Use finite heights.");
			}
		}

		public override void Band(TerrainRaster raster, int band, PcgTerrainWork work)
		{
			var window = raster.Window;
			int start = window.y + band * TerrainRaster.BandRows;
			int end = Math.Min(window.yMax, start + TerrainRaster.BandRows);
			foreach (var brush in Brushes)
			{
				float scale = brush.RadiusA / Extent;
				if (scale <= 0)
				{
					continue;
				}
				var rect = brush.Window(raster.Grid, Resolution, 0);
				float radius = Radius * scale;
				float height = ScaleHeight ? Height * scale : Height;
				var random = new Unity.Mathematics.Random(math.max(1u, math.hash(new float3(brush.A.x, brush.A.z, Seed))));
				var shift = random.NextFloat2(-500, 500);
				float circle = Lobes / (2 * math.PI);
				for (int z = Math.Max(start, rect.y); z < Math.Min(end, rect.yMax); z++)
				{
					float dz = (float)(raster.Grid.WorldZ(z) - brush.A.z);
					for (int x = rect.x; x < rect.xMax; x++)
					{
						work.Step();
						float dx = (float)(raster.Grid.WorldX(x) - brush.A.x);
						float distance = MathF.Sqrt(dx * dx + dz * dz);
						float outline = 1;
						if (Irregularity > 0 && distance > 0)
						{
							outline += Irregularity * noise.snoise(shift + new float2(dx, dz) / distance * circle);
						}
						float position = distance / (radius * outline);
						if (position >= Reach)
						{
							continue;
						}
						float fade = TerrainRaster.Feather(position - Reach * (1 - Blend), Reach * Blend);
						float value = Sample(position) * height + Lift;
						int index = (z - window.y) * window.width + x - window.x;
						if (Add)
						{
							raster.Mask[index] = 1;
							raster.Meters[index] += value * fade;
						}
						else if (fade > raster.Mask[index])
						{
							raster.Mask[index] = fade;
							raster.Meters[index] = brush.A.y + value;
						}
					}
				}
			}
		}

		private float Sample(float position)
		{
			float cell = position / Reach * (Profile.Length - 1);
			int index = Math.Min((int)cell, Profile.Length - 2);
			return Profile[index] + (Profile[index + 1] - Profile[index]) * (cell - index);
		}
	}
}

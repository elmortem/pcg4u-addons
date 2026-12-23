using System;
using PCG.Noises;
using Unity.Mathematics;
using UnityEngine;

namespace PCG.Terrain
{
	public abstract class TerrainNoiseField : TerrainField
	{
		public TerrainHeights Ground;
		public bool Whole;
		public NoiseData Noise;
		public float Wavelength;
		public float WarpDistance;
		public float WarpLength;
		public Vector2 Heights;
		public float HeightFeather;
		public Vector2 Degrees;
		public float SlopeFeather;

		protected virtual float Shift(float noise)
		{
			return 0;
		}

		protected abstract float Shape(float ground, float noise, ref float mask);

		public virtual void Validate()
		{
			if (!(Wavelength > 0) || !float.IsFinite(Wavelength))
			{
				throw new ArgumentException("Use a positive Wavelength.");
			}
			if (!(WarpDistance >= 0) || !float.IsFinite(WarpDistance) || WarpDistance > 0 && !(WarpLength > 0))
			{
				throw new ArgumentException("Use a nonnegative Warp Distance and a positive Warp Length.");
			}
			if (!(Heights.x <= Heights.y) || !(HeightFeather >= 0))
			{
				throw new ArgumentException("Use an increasing height interval and a nonnegative feather.");
			}
			if (!(Degrees.x >= 0 && Degrees.y <= 90 && Degrees.x <= Degrees.y) || !(SlopeFeather >= 0))
			{
				throw new ArgumentException("Use an increasing slope interval in [0,90] and a nonnegative feather.");
			}
		}

		public override void Band(TerrainRaster raster, int band, PcgTerrainWork work)
		{
			if (!Whole)
			{
				raster.PaintBand(band, work);
			}
			var window = raster.Window;
			bool slopes = Degrees.x > 0 || Degrees.y < 90;
			int start = window.y + band * TerrainRaster.BandRows;
			int end = Math.Min(window.yMax, start + TerrainRaster.BandRows);
			for (int z = start; z < end; z++)
			{
				double wz = raster.Grid.WorldZ(z);
				int index = (z - window.y) * window.width;
				for (int x = window.x; x < window.xMax; x++, index++)
				{
					work.Step();
					float mask = Whole ? 1 : raster.Mask[index];
					if (mask <= 0)
					{
						continue;
					}
					double wx = raster.Grid.WorldX(x);
					float ground = Ground.Height(wx, wz);
					float noise = Noise != null ? Sample(wx, wz) : 0;
					float level = ground + Shift(noise);
					mask *= TerrainRaster.Feather(Math.Max(Heights.x - level, level - Heights.y), HeightFeather);
					if (mask > 0 && slopes)
					{
						float angle = Ground.Slope(wx, wz);
						mask *= TerrainRaster.Feather(Math.Max(Degrees.x - angle, angle - Degrees.y), SlopeFeather);
					}
					float meters = mask > 0 ? Shape(ground, noise, ref mask) : 0;
					raster.Mask[index] = mask;
					if (raster.Meters.Length > 0)
					{
						raster.Meters[index] = meters;
					}
				}
			}
		}

		private float Sample(double x, double z)
		{
			if (WarpDistance > 0)
			{
				var cell = new float2((float)(x / WarpLength), (float)(z / WarpLength));
				float bendX = noise.snoise(cell + new float2(17.3f, 5.1f));
				float bendZ = noise.snoise(cell + new float2(-8.7f, 31.9f));
				x += bendX * WarpDistance;
				z += bendZ * WarpDistance;
			}
			return Noise.GetValue((float)(x / Wavelength), (float)(z / Wavelength));
		}
	}
}

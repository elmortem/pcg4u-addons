using System;

namespace PCG.Terrain
{
	public sealed class SplatByHeightField : TerrainNoiseField
	{
		public float HeightShift;
		public float Coverage;
		public float PatchFeather;

		public override void Validate()
		{
			base.Validate();
			if (!float.IsFinite(HeightShift) || !(Coverage >= 0 && Coverage <= 1) || !(PatchFeather >= 0))
			{
				throw new ArgumentException("Use a finite Height Shift, a Coverage from zero to one and a nonnegative Patch Feather.");
			}
		}

		protected override float Shift(float noise)
		{
			return Noise != null ? (noise * 2 - 1) * HeightShift : 0;
		}

		protected override float Shape(float ground, float noise, ref float mask)
		{
			if (Noise != null && Coverage < 1)
			{
				mask *= TerrainRaster.Feather(1 - Coverage - noise, PatchFeather);
			}
			return 0;
		}
	}
}

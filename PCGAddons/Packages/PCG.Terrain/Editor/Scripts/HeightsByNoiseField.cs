using System;

namespace PCG.Terrain
{
	public sealed class HeightsByNoiseField : TerrainNoiseField
	{
		public float Amplitude;
		public float Middle;
		public float Terrace;
		public float Sharpness;
		public float Lift;
		public bool Add;

		public override void Validate()
		{
			base.Validate();
			if (!float.IsFinite(Amplitude) || !float.IsFinite(Middle) || !float.IsFinite(Lift))
			{
				throw new ArgumentException("Use finite heights.");
			}
			if (!(Terrace >= 0) || !float.IsFinite(Terrace) || !(Sharpness >= 0 && Sharpness <= 1))
			{
				throw new ArgumentException("Use a nonnegative Terrace Height and a sharpness from zero to one.");
			}
		}

		protected override float Shape(float ground, float noise, ref float mask)
		{
			float change = Lift + (Noise != null ? (noise - Middle) * Amplitude : 0);
			float level = Add ? ground + change : change;
			if (Terrace > 0)
			{
				level = Step(level);
			}
			return Add ? level - ground : level;
		}

		private float Step(float level)
		{
			float position = level / Terrace;
			float floor = MathF.Floor(position);
			float part = position - floor;
			float edge = Math.Clamp((part - Sharpness) / Math.Max(1 - Sharpness, 1e-3f), 0, 1);
			float smooth = edge * edge * (3 - 2 * edge);
			return (floor + part + (smooth - part) * Sharpness) * Terrace;
		}
	}
}

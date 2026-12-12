using System;
using UnityEngine;

namespace PCG.Terrain
{
	public readonly struct TerrainBrush
	{
		public readonly Vector3 A;
		public readonly Vector3 B;
		public readonly float RadiusA;
		public readonly float RadiusB;

		public TerrainBrush(Vector3 a, Vector3 b, float radiusA, float radiusB)
		{
			if (!float.IsFinite(a.x) || !float.IsFinite(a.y) || !float.IsFinite(a.z)
				|| !float.IsFinite(b.x) || !float.IsFinite(b.y) || !float.IsFinite(b.z)
				|| !float.IsFinite(radiusA) || !float.IsFinite(radiusB) || radiusA < 0 || radiusB < 0)
			{
				throw new ArgumentException("Use finite brush locations and nonnegative radii.");
			}
			A = a;
			B = b;
			RadiusA = radiusA;
			RadiusB = radiusB;
		}

		public RectInt Window(PcgTerrainGrid grid, int resolution, float falloff)
		{
			double pad = Math.Max(RadiusA, RadiusB) + falloff;
			int left = Clip(Math.Floor((Math.Min(A.x, B.x) - pad - grid.OriginX) / grid.SpacingX));
			int bottom = Clip(Math.Floor((Math.Min(A.z, B.z) - pad - grid.OriginZ) / grid.SpacingZ));
			int right = Clip(Math.Floor((Math.Max(A.x, B.x) + pad - grid.OriginX) / grid.SpacingX) + 1);
			int top = Clip(Math.Floor((Math.Max(A.z, B.z) + pad - grid.OriginZ) / grid.SpacingZ) + 1);
			return new RectInt(left, bottom, right - left, top - bottom);

			int Clip(double value)
			{
				return (int)Math.Clamp(value, 0, resolution);
			}
		}
	}
}

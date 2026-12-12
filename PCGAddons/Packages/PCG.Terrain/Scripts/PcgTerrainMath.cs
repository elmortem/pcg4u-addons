using System;
using UnityEngine;

namespace PCG.Terrain
{
	public static class PcgTerrainMath
	{
		public const int MaxLevel = 32766;

		public static ushort EncodeHeight(float meters, float origin, float size)
		{
			if (!(size > 0) || !float.IsFinite(size) || !float.IsFinite(meters) || !float.IsFinite(origin))
			{
				throw new ArgumentException("Heights must be finite. Use a positive vertical size.");
			}
			return (ushort)Mathf.RoundToInt(Mathf.Clamp01((meters - origin) / size) * MaxLevel);
		}

		public static float Blend(float below, float value, float amount, PcgTerrainHeightMode mode)
		{
			switch (mode)
			{
				case PcgTerrainHeightMode.Alpha:
					return below + (value - below) * amount;
				case PcgTerrainHeightMode.Add:
					return below + value * amount;
				case PcgTerrainHeightMode.Min:
					return below + Math.Min(0, value - below) * amount;
				case PcgTerrainHeightMode.Max:
					return below + Math.Max(0, value - below) * amount;
				default:
					throw new ArgumentOutOfRangeException(nameof(mode));
			}
		}

		internal static int Area(RectInt bounds)
		{
			if (bounds.width < 0 || bounds.height < 0 || (long)bounds.x + bounds.width > int.MaxValue || (long)bounds.y + bounds.height > int.MaxValue)
			{
				throw new ArgumentException("Invalid terrain bounds.", nameof(bounds));
			}
			return checked(bounds.width * bounds.height);
		}

		internal static RectInt Intersect(RectInt a, RectInt b)
		{
			int left = Math.Max(a.x, b.x);
			int bottom = Math.Max(a.y, b.y);
			int right = Math.Min(a.xMax, b.xMax);
			int top = Math.Min(a.yMax, b.yMax);
			if (left >= right || bottom >= top)
			{
				return default;
			}
			return new RectInt(left, bottom, right - left, top - bottom);
		}
	}
}

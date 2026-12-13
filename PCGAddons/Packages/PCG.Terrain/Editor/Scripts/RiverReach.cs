using System;
using UnityEngine;

namespace PCG.Terrain
{
	public readonly struct RiverReach
	{
		public readonly Vector3 Start;
		public readonly Vector3 End;
		public readonly float Radius;
		public readonly float EndRadius;
		public readonly float Bend;
		internal readonly int Path;

		public static float MinimumRadius(Vector3 delta, float dx, float dz)
		{
			float length2 = delta.x * delta.x + delta.z * delta.z;
			if (length2 < .000001f)
			{
				return .75f * Mathf.Min(dx, dz);
			}
			float x = delta.z * dx;
			float z = delta.x * dz;
			return .75f * Mathf.Sqrt((x * x + z * z) / length2);
		}

		public RiverReach(Vector3 start, Vector3 end, float radius, float endRadius, float bend)
			: this(start, end, radius, endRadius, bend, -1)
		{
		}

		internal RiverReach(Vector3 start, Vector3 end, float radius, float endRadius, float bend, int path)
		{
			if (!float.IsFinite(start.sqrMagnitude + end.sqrMagnitude + radius + endRadius + bend)
				|| radius <= 0 || endRadius <= 0)
			{
				throw new ArgumentException("Use finite river coordinates and positive widths.");
			}
			Start = start;
			End = end;
			Radius = radius;
			EndRadius = endRadius;
			Bend = Mathf.Clamp(bend, -1, 1);
			Path = path;
		}
	}
}

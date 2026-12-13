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

		public RiverReach(Vector3 start, Vector3 end, float radius, float endRadius, float bend)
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
		}
	}
}

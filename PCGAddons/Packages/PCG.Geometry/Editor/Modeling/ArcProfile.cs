using System;
using Unity.Mathematics;
using UnityEngine;

namespace PCG.Geometry
{
	public static class ArcProfile
	{
		public static GeometrySection Build(Vector2 center, Vector2 radii, float start, float sweep,
			int segments, Vector2 extension, bool closed, float station, GeometryWork work)
		{
			if (!math.isfinite(start) || !math.isfinite(sweep) || sweep == 0f || Math.Abs(sweep) > 360f
				|| radii.x <= 0f || radii.y <= 0f || !math.isfinite(station))
			{
				throw new ArgumentException("Set positive radii, a finite start and station, and a nonzero sweep up to one turn.");
			}
			bool full = Math.Abs(sweep) == 360f;
			int legs = extension.Equals(Vector2.zero) ? 0 : 1;
			if (full && legs != 0)
			{
				throw new ArgumentException("Use a partial arc for straight extensions.");
			}
			int extra = full ? 0 : 1 + 2 * legs;
			if (segments < (full ? 3 : 1) || segments > GeometryWork.MaxProfilePoints - extra)
			{
				throw new ArgumentException("Use at least one segment for an arc or three for a full ellipse. Keep the outline within 4096 points.");
			}

			var points = new Vector2[segments + extra];
			for (int i = 0; i < points.Length - 2 * legs; i++)
			{
				work.Step();
				double angle = (start % 360f + (double)sweep * i / segments) * (Math.PI / 180.0);
				double x = Math.Cos(angle);
				double y = Math.Sin(angle);
				points[i + legs] = center + new Vector2(Math.Abs(x) < 1e-15 ? 0 : (float)(radii.x * x),
					Math.Abs(y) < 1e-15 ? 0 : (float)(radii.y * y));
			}
			if (legs != 0)
			{
				points[0] = points[1] + extension;
				points[points.Length - 1] = points[points.Length - 2] + extension;
			}
			var section = new GeometrySection
			{
				Closed = closed || full,
				Station = station,
				Points = SectionMath.Clean(points, closed || full, work)
			};
			if (section.Count != points.Length)
			{
				throw new ArgumentException("Arc samples coincide. Reduce the number of segments or increase the radius.");
			}
			section.Attributes.EnsureCount(section.Count);
			return section;
		}
	}
}

using System;
using System.Collections.Generic;
using PCG.Sweep;
using Unity.Mathematics;
using UnityEngine;

namespace PCG.Geometry
{
	public static class ProfileSolids
	{
		public static GeometryMesh Extrude(SweepProfile profile, float depth, float thickness,
			float bevel, int bevelSteps, bool caps, GeometryWork work)
		{
			if (profile == null || profile.Points.Length == 0)
			{
				return new GeometryMesh();
			}
			if (!profile.Closed)
			{
				throw new ArgumentException("Extrusion requires a closed profile.");
			}
			if (!math.isfinite(depth) || !math.isfinite(thickness) || !math.isfinite(bevel)
				|| depth <= 0 || thickness < 0 || bevel < 0 || bevel * 2 >= depth
				|| (thickness > 0 && bevel * 2 >= thickness) || (bevel > 0 && bevelSteps < 1))
			{
				throw new ArgumentException("Use positive depth and nonnegative thickness and bevel. Two bevels must fit the depth and wall.");
			}

			Vector2[] outside = SectionMath.Read(profile, work);
			int steps = bevel == 0f ? 0 : bevelSteps;
			long sides = outside.Length * (1L + 2L * steps) * (thickness > 0 ? 2L : 1L);
			GeometryWork.CheckSize(sides * 4, sides * 2);
			var draft = new GeometryDraft(work);
			float end = depth * 0.5f;
			var outerRim = Wall(draft, outside, end, 0, bevel, steps, work);
			if (thickness > 0f)
			{
				var innerRim = Wall(draft, outside, end, thickness, bevel, steps, work);
				if (caps)
				{
					draft.Rim(outerRim, innerRim, -end, true);
					draft.Rim(outerRim, innerRim, end, false);
				}
			}
			else if (caps)
			{
				draft.Cap(outerRim, -end, true);
				draft.Cap(outerRim, end, false);
			}
			return draft.Finish();
		}

		private static Vector2[] Wall(GeometryDraft draft, Vector2[] outside, float end,
			float distance, float bevel, int steps, GeometryWork work)
		{
			bool inside = distance > 0;
			var previous = SectionMath.Inset(outside, distance, work);
			float z = end - bevel;
			draft.Band(previous, -z, previous, z, true, inside ? GeometrySurface.Interior : GeometrySurface.Side, inside);
			for (int i = 1; i <= steps; i++)
			{
				float angle = math.PI * 0.5f * i / steps;
				float cut = i == steps ? bevel : bevel * (1f - math.cos(angle));
				float nextZ = i == steps ? end : end - bevel + bevel * math.sin(angle);
				var next = SectionMath.Inset(outside, distance + (inside ? -cut : cut), work);
				draft.Band(next, -nextZ, previous, -z, true, GeometrySurface.Bevel, inside);
				draft.Band(previous, z, next, nextZ, true, GeometrySurface.Bevel, inside);
				previous = next;
				z = nextZ;
			}
			return previous;
		}

		public static GeometryMesh Revolve(SweepProfile profile, float radiusOffset, int segments,
			bool caps, GeometryWork work)
		{
			if (profile == null || profile.Points.Length == 0)
			{
				return new GeometryMesh();
			}
			if (segments < 3 || !math.isfinite(radiusOffset))
			{
				throw new ArgumentException("Use at least three segments and a finite radius offset.");
			}
			Vector2[] points = SectionMath.Read(profile, work);
			for (int i = 0; i < points.Length; i++)
			{
				points[i].x += radiusOffset;
				if (points[i].x < 0f || !math.isfinite(points[i].x))
				{
					throw new ArgumentException("The profile crosses the rotation axis. Increase the radius offset.");
				}
				if (points[i].x == 0 && (profile.Closed || i > 0 && i < points.Length - 1))
				{
					throw new ArgumentException("Only the ends of an open profile can touch the rotation axis.");
				}
			}
			if (!profile.Closed && points[0].y > points[points.Length - 1].y)
			{
				Array.Reverse(points);
			}

			var path = new List<Vector2>(points);
			bool startCap = false;
			bool endCap = false;
			if (profile.Closed)
			{
				path.Add(points[0]);
			}
			else if (caps)
			{
				var first = points[0];
				var last = points[points.Length - 1];
				if (first.x > 0)
				{
					path.Insert(0, new Vector2(0f, first.y));
					startCap = true;
				}
				if (last.x > 0)
				{
					path.Add(new Vector2(0f, last.y));
					endCap = true;
				}
				if (first.y == last.y)
				{
					throw new ArgumentException("The two end caps are coplanar. Disable caps or change the end heights.");
				}
				SectionMath.Clean(path, true, work);
			}

			long faces = (long)(path.Count - 1) * segments;
			GeometryWork.CheckSize(faces * 4, faces * 2);
			var draft = new GeometryDraft(work);
			for (int i = 0; i + 1 < path.Count; i++)
			{
				var a = path[i];
				var b = path[i + 1];
				if (a.x == 0f && b.x == 0f)
				{
					throw new ArgumentException("A segment on the rotation axis cannot form a surface.");
				}
				bool isCap = startCap && i == 0 || endCap && i == path.Count - 2;
				var p = new Vector3(a.x, a.y, 0);
				var q = new Vector3(b.x, b.y, 0);
				for (int k = 1; k <= segments; k++)
				{
					float angle = k == segments ? 0f : 2f * math.PI * k / segments;
					float c = math.cos(angle);
					float s = math.sin(angle);
					var r = new Vector3(b.x * c, b.y, b.x * s);
					var t = new Vector3(a.x * c, a.y, a.x * s);
					draft.Quad(p, q, r, t, (float)i / (path.Count - 1), (float)(i + 1) / (path.Count - 1),
						(float)(k - 1) / segments, (float)k / segments, isCap ? GeometrySurface.Cap : GeometrySurface.Side);
					p = t;
					q = r;
				}
			}
			return draft.Finish();
		}
	}
}

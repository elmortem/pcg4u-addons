using System;
using Unity.Mathematics;
using UnityEngine;

namespace PCG.Geometry
{
	public static class GeometryDeformation
	{
		public static GeometryMesh Apply(GeometryMesh source, Vector3 axis, Vector3 pivot, float endScale,
			float twist, Vector3 endOffset, float bend, Vector3 bendDirection, GeometryWork work)
		{
			if (source == null || source.Count == 0)
			{
				return new GeometryMesh();
			}
			if (axis.sqrMagnitude < 1e-10f || !math.isfinite(axis.sqrMagnitude) || !math.isfinite(endScale)
				|| endScale <= 0 || !math.isfinite(twist) || !math.isfinite(bend))
			{
				throw new ArgumentException("Use a finite axis, positive end scale and finite angles.");
			}
			axis.Normalize();
			bendDirection -= axis * Vector3.Dot(bendDirection, axis);
			if (bend != 0f && (!math.isfinite(bendDirection.sqrMagnitude) || bendDirection.sqrMagnitude < 1e-10f))
			{
				throw new ArgumentException("Bend direction must have a component perpendicular to the axis.");
			}
			bendDirection.Normalize();
			endOffset -= axis * Vector3.Dot(endOffset, axis);

			float low = float.PositiveInfinity;
			float high = float.NegativeInfinity;
			foreach (var p in source.Vertices)
			{
				work.Step();
				float distance = Vector3.Dot(p - pivot, axis);
				low = math.min(low, distance);
				high = math.max(high, distance);
			}
			float span = high - low;
			if (!math.isfinite(span) || span < 1e-6f)
			{
				throw new ArgumentException("The mesh needs a nonzero span along its deformation axis.");
			}
			float angle = math.radians(bend);
			float curvature = angle / span;
			var result = new GeometryMesh
			{
				Vertices = new Vector3[source.Vertices.Length],
				Uvs = (Vector2[])source.Uvs.Clone(),
				Triangles = (int[])source.Triangles.Clone()
			};
			result.Attributes.Append(source.Attributes);
			for (int i = 0; i < source.Vertices.Length; i++)
			{
				work.Step();
				var local = source.Vertices[i] - pivot;
				float distance = Vector3.Dot(local, axis);
				float t = (distance - low) / span;
				var radial = local - axis * distance;
				math.sincos(math.radians(twist) * t, out float sinTwist, out float cosTwist);
				radial = (radial * cosTwist + Vector3.Cross(axis, radial) * sinTwist) * math.lerp(1f, endScale, t) + endOffset * t;
				var point = pivot + axis * distance + radial;
				if (math.abs(angle) > 1e-6f)
				{
					float h = Vector3.Dot(radial, bendDirection);
					if (h * curvature >= 1f)
					{
						throw new ArgumentException("The bend folds across its center of curvature. Reduce the angle or the width.");
					}
					float theta = angle * t;
					math.sincos(theta, out float sin, out float cos);
					float half = math.sin(theta * 0.5f);
					var axisPoint = axis * (low + sin / curvature) + bendDirection * (2f * half * half / curvature);
					point = pivot + axisPoint + radial + h * (bendDirection * (cos - 1f) - axis * sin);
				}
				if (!math.isfinite(point.sqrMagnitude))
				{
					throw new ArgumentException("Deformation produced an invalid coordinate.");
				}
				result.Vertices[i] = point;
			}
			return result;
		}
	}
}

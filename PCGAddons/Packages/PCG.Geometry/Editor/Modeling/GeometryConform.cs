using System;
using Unity.Mathematics;
using UnityEngine;

namespace PCG.Geometry
{
	public static class GeometryConform
	{
		public static GeometryMesh Apply(GeometryMesh source, GeometryMesh target, Vector3 axis, Vector3 origin,
			float offset, float strength, bool keepOutside, GeometryWork work)
		{
			if (source == null || source.Count == 0 || target == null || target.Count == 0)
			{
				return new GeometryMesh();
			}
			if (!math.isfinite(axis.sqrMagnitude) || axis.sqrMagnitude <= 1e-10f || !math.isfinite(origin.sqrMagnitude)
				|| !math.isfinite(offset) || !math.isfinite(strength) || strength < 0f || strength > 1f)
			{
				throw new ArgumentException("Set a nonzero axis, finite origin and offset, and strength from zero to one.");
			}
			GeometryWork.CheckSize(source.Vertices.Length, source.Count);
			GeometryWork.CheckSize(target.Vertices.Length, target.Count);
			var normal = math.normalize(new double3(axis.x, axis.y, axis.z));
			var surface = new SurfaceHeightIndex(target, normal, origin, work);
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
				var p = source.Vertices[i];
				if (strength > 0 && surface.TrySample(p, out double height))
				{
					var movement = normal * ((height + offset) * strength);
					p = new Vector3((float)(p.x + movement.x), (float)(p.y + movement.y), (float)(p.z + movement.z));
				}
				else if (strength > 0 && !keepOutside)
				{
					throw new ArgumentException($"Source vertex {i} misses the target. Check the axis and coverage or enable Keep Outside.");
				}
				if (!math.isfinite(p.sqrMagnitude))
				{
					throw new ArgumentException("The projection produced an invalid coordinate.");
				}
				result.Vertices[i] = p;
			}
			var indices = result.Triangles;
			for (int i = 0; i < indices.Length; i += 3)
			{
				work.Step();
				var a = result.Vertices[indices[i]];
				var b = result.Vertices[indices[i + 1]];
				var c = result.Vertices[indices[i + 2]];
				float area = Vector3.Cross(b - a, c - a).sqrMagnitude;
				if (!math.isfinite(area) || area < 1e-24f)
				{
					throw new ArgumentException("The projection collapsed a triangle. Check the source and projection axis.");
				}
			}
			return result;
		}
	}
}

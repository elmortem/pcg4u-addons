using System;
using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;

namespace PCG.Geometry
{
	public static class FaceOperations
	{
		public static GeometryMesh Subdivide(GeometryMesh source, int levels, GeometryWork work)
		{
			if (levels < 0)
			{
				throw new ArgumentException("Subdivision levels must be nonnegative.");
			}
			if (source == null || source.Count == 0)
			{
				return new GeometryMesh();
			}
			long count = source.Count;
			for (int level = 0; level < levels; level++)
			{
				count *= 4;
				GeometryWork.CheckSize(0, count);
			}
			for (int level = 0; level < levels; level++)
			{
				source = SubdivideOnce(source, work);
			}
			return source;
		}

		private static GeometryMesh SubdivideOnce(GeometryMesh source, GeometryWork work)
		{
			var vertices = new List<Vector3>(source.Vertices);
			var uvs = new List<Vector2>(source.Uvs);
			var triangles = new int[source.Triangles.Length * 4];
			var parents = new int[source.Count * 4];
			var midpoints = new Dictionary<(int, int), int>();
			int cursor = 0;
			for (int face = 0; face < source.Count; face++)
			{
				work.Step();
				int a = source.Triangles[face * 3];
				int b = source.Triangles[face * 3 + 1];
				int c = source.Triangles[face * 3 + 2];
				int ab = Midpoint(a, b);
				int bc = Midpoint(b, c);
				int ca = Midpoint(c, a);
				Add(a, ab, ca, face);
				Add(ab, b, bc, face);
				Add(ca, bc, c, face);
				Add(ab, bc, ca, face);
			}

			var result = new GeometryMesh { Vertices = vertices.ToArray(), Uvs = uvs.ToArray(), Triangles = triangles };
			result.Attributes.AppendRows(source.Attributes, parents);
			return result;

			int Midpoint(int a, int b)
			{
				var key = a < b ? (a, b) : (b, a);
				if (midpoints.TryGetValue(key, out int existing))
				{
					return existing;
				}
				GeometryWork.CheckSize(vertices.Count + 1, parents.Length);
				int index = vertices.Count;
				vertices.Add((vertices[a] + vertices[b]) * 0.5f);
				uvs.Add((uvs[a] + uvs[b]) * 0.5f);
				midpoints.Add(key, index);
				return index;
			}

			void Add(int a, int b, int c, int parent)
			{
				parents[cursor / 3] = parent;
				triangles[cursor++] = a;
				triangles[cursor++] = b;
				triangles[cursor++] = c;
			}
		}

		public static (GeometryMesh Selected, GeometryMesh Remainder) Select(GeometryMesh source, int surface,
			Vector3 direction, float angle, float minArea, GeometryWork work)
		{
			if (source == null || source.Count == 0)
			{
				return (new GeometryMesh(), new GeometryMesh());
			}
			if (surface < -1 || !math.isfinite(angle) || angle < 0 || angle > 180 || !math.isfinite(minArea) || minArea < 0)
			{
				throw new ArgumentException("Use a nonnegative minimum area, an angle from 0 to 180 and a surface of -1 or higher.");
			}
			if (angle < 180 && (!math.isfinite(direction.sqrMagnitude) || direction.sqrMagnitude < 1e-10f))
			{
				throw new ArgumentException("The direction filter needs a nonzero finite vector.");
			}
			var accepted = new List<int>();
			var rejected = new List<int>();
			var tags = source.Attributes.GetColumn<int>(GeometryMesh.Surface);
			var axis = direction.normalized;
			float cosine = math.cos(math.radians(angle));
			for (int i = 0; i < source.Count; i++)
			{
				work.Step();
				Vector3 a = source.Vertices[source.Triangles[i * 3]];
				var b = source.Vertices[source.Triangles[i * 3 + 1]];
				var c = source.Vertices[source.Triangles[i * 3 + 2]];
				var normal = Vector3.Cross(b - a, c - a);
				float size = normal.magnitude;
				bool keep = (surface < 0 || tags != null && tags.Values[i] == surface)
					&& size * 0.5f >= minArea
					&& (angle == 180 || Vector3.Dot(axis, normal) >= (cosine - 1e-6f) * size);
				(keep ? accepted : rejected).Add(i);
			}
			return (CopyFaces(source, accepted, work), CopyFaces(source, rejected, work));
		}

		private static GeometryMesh CopyFaces(GeometryMesh source, List<int> faces, GeometryWork work)
		{
			var vertices = new List<Vector3>();
			var uvs = new List<Vector2>();
			var triangles = new int[faces.Count * 3];
			var map = new Dictionary<int, int>();
			int cursor = 0;
			foreach (int face in faces)
			{
				work.Step();
				for (int j = 0; j < 3; j++)
				{
					int old = source.Triangles[face * 3 + j];
					if (!map.TryGetValue(old, out int index))
					{
						index = vertices.Count;
						map.Add(old, index);
						vertices.Add(source.Vertices[old]);
						uvs.Add(source.Uvs[old]);
					}
					triangles[cursor++] = index;
				}
			}
			var result = new GeometryMesh { Vertices = vertices.ToArray(), Uvs = uvs.ToArray(), Triangles = triangles };
			result.Attributes.AppendRows(source.Attributes, faces);
			return result;
		}
	}
}

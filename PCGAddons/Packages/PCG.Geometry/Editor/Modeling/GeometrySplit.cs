using System;
using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;

namespace PCG.Geometry
{
	public static class GeometrySplit
	{
		public static (GeometryMesh Positive, GeometryMesh Negative) Apply(GeometryMesh source,
			Vector3 origin, Vector3 normal, GeometryWork work)
		{
			if (source == null || source.Count == 0)
			{
				return (new GeometryMesh(), new GeometryMesh());
			}
			if (!math.isfinite(origin.sqrMagnitude) || !math.isfinite(normal.sqrMagnitude) || normal.sqrMagnitude <= 1e-10f)
			{
				throw new ArgumentException("The cutting plane needs a finite origin and a nonzero normal.");
			}
			GeometryWork.CheckSize(source.Vertices.Length, source.Count);
			var distances = new double[source.Vertices.Length];
			for (int i = 0; i < distances.Length; i++)
			{
				work.Step();
				var p = source.Vertices[i];
				distances[i] = ((double)p.x - origin.x) * normal.x + ((double)p.y - origin.y) * normal.y
					+ ((double)p.z - origin.z) * normal.z;
				if (!math.isfinite(distances[i]))
				{
					throw new ArgumentException("Plane cuts require finite coordinates.");
				}
			}
			return (Side(source, distances, 1, work), Side(source, distances, -1, work));
		}

		private static GeometryMesh Side(GeometryMesh source, double[] distances, int side, GeometryWork work)
		{
			var vertices = new List<Vector3>();
			var uvs = new List<Vector2>();
			var indices = new List<int>();
			var parents = new List<int>();
			var map = new Dictionary<(int, int), int>();
			var polygon = new int[4];
			for (int face = 0; face < source.Count; face++)
			{
				work.Step();
				int offset = face * 3;
				double d0 = side * distances[source.Triangles[offset]];
				double d1 = side * distances[source.Triangles[offset + 1]];
				double d2 = side * distances[source.Triangles[offset + 2]];
				if (d0 <= 0 && d1 <= 0 && d2 <= 0 && (side < 0 || d0 < 0 || d1 < 0 || d2 < 0))
				{
					continue;
				}

				int count = 0;
				for (int i = 0; i < 3; i++)
				{
					int a = source.Triangles[offset + i];
					int b = source.Triangles[offset + (i + 1) % 3];
					if (distances[a] * side >= 0)
					{
						polygon[count++] = Vertex(a, a);
					}
					if (distances[a] * distances[b] < 0)
					{
						polygon[count++] = distances[a] < 0 ? Vertex(a, b) : Vertex(b, a);
					}
				}
				for (int i = 2; i < count; i++)
				{
					int a = polygon[0];
					int b = polygon[i - 1];
					int c = polygon[i];
					var cross = Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]);
					if (cross.Equals(Vector3.zero))
					{
						continue;
					}
					GeometryWork.CheckSize(vertices.Count, parents.Count + 1);
					indices.Add(a);
					indices.Add(b);
					indices.Add(c);
					parents.Add(face);
				}
			}
			var result = new GeometryMesh
			{
				Vertices = vertices.ToArray(),
				Uvs = uvs.ToArray(),
				Triangles = indices.ToArray()
			};
			result.Attributes.AppendRows(source.Attributes, parents);
			return result;

			int Vertex(int a, int b)
			{
				if (map.TryGetValue((a, b), out int index))
				{
					return index;
				}
				index = vertices.Count;
				GeometryWork.CheckSize(index + 1, parents.Count);
				map.Add((a, b), index);
				var p = source.Vertices[a];
				var uv = source.Uvs[a];
				if (a != b)
				{
					double t = distances[a] / (distances[a] - distances[b]);
					var q = source.Vertices[b];
					var end = source.Uvs[b];
					p = new Vector3(Interpolate(p.x, q.x, t), Interpolate(p.y, q.y, t), Interpolate(p.z, q.z, t));
					uv = new Vector2(Interpolate(uv.x, end.x, t), Interpolate(uv.y, end.y, t));
				}
				vertices.Add(p);
				uvs.Add(uv);
				return index;
			}
		}

		private static float Interpolate(float a, float b, double t)
		{
			return (float)(a + ((double)b - a) * t);
		}
	}
}

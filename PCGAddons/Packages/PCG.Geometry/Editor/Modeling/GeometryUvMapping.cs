using System;
using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;

namespace PCG.Geometry
{
	public static class GeometryUvMapping
	{
		public static GeometryMesh Map(GeometryMesh source, GeometryUvMode mode, Vector3 origin, Vector2 scale,
			float rotation, Vector2 offset, GeometryWork work)
		{
			if (source == null || source.Count == 0)
			{
				return new GeometryMesh();
			}
			math.sincos(math.radians(rotation), out float sin, out float cos);
			var vertices = new List<Vector3>(source.Vertices.Length);
			var coordinates = new List<Vector2>(source.Uvs.Length);
			var indices = new int[source.Triangles.Length];
			var remap = new Dictionary<(int, Vector2), int>();
			var corners = new Vector3[3];
			var uvs = new Vector2[3];
			for (int i = 0; i < indices.Length; i += 3)
			{
				work.Step();
				for (int j = 0; j < 3; j++)
				{
					corners[j] = source.Vertices[source.Triangles[i + j]] - origin;
				}
				if (mode == GeometryUvMode.Cylinder)
				{
					Cylinder(corners, uvs);
				}
				else
				{
					var projection = mode;
					float sign = 1f;
					if (mode == GeometryUvMode.Box)
					{
						var n = Vector3.Cross(corners[1] - corners[0], corners[2] - corners[0]);
						float x = math.abs(n.x);
						float y = math.abs(n.y);
						float z = math.abs(n.z);
						if (x >= y && x >= z)
						{
							projection = GeometryUvMode.YZ;
							sign = math.sign(n.x);
						}
						else if (y >= z)
						{
							projection = GeometryUvMode.XZ;
							sign = -math.sign(n.y);
						}
						else
						{
							projection = GeometryUvMode.XY;
							sign = math.sign(n.z);
						}
					}
					for (int j = 0; j < 3; j++)
					{
						var p = corners[j];
						uvs[j] = projection switch
						{
							GeometryUvMode.Existing => source.Uvs[source.Triangles[i + j]],
							GeometryUvMode.XY => new Vector2(p.x * sign, p.y),
							GeometryUvMode.XZ => new Vector2(p.x * sign, p.z),
							GeometryUvMode.YZ => new Vector2(p.y * sign, p.z),
							_ => throw new ArgumentOutOfRangeException(nameof(mode))
						};
					}
				}
				for (int j = 0; j < 3; j++)
				{
					int vertex = source.Triangles[i + j];
					var uv = Vector2.Scale(uvs[j], scale);
					uv = new Vector2(uv.x * cos - uv.y * sin, uv.x * sin + uv.y * cos) + offset;
					if (!math.isfinite(uv.x) || !math.isfinite(uv.y))
					{
						throw new ArgumentException("The projection produced an invalid texture coordinate.");
					}
					var key = (vertex, uv);
					if (!remap.TryGetValue(key, out int output))
					{
						GeometryWork.CheckSize(vertices.Count + 1, source.Count);
						output = vertices.Count;
						remap.Add(key, output);
						vertices.Add(source.Vertices[vertex]);
						coordinates.Add(uv);
					}
					indices[i + j] = output;
				}
			}
			var result = new GeometryMesh { Vertices = vertices.ToArray(), Uvs = coordinates.ToArray(), Triangles = indices };
			result.Attributes.Append(source.Attributes);
			return result;
		}

		private static void Cylinder(Vector3[] points, Vector2[] uvs)
		{
			var normal = Vector3.Cross(points[1] - points[0], points[2] - points[0]);
			if (normal.x * normal.x + normal.z * normal.z <= normal.y * normal.y * 1e-12f)
			{
				float sign = -math.sign(normal.y);
				for (int i = 0; i < 3; i++)
				{
					uvs[i] = new Vector2(points[i].x * sign, points[i].z);
				}
				return;
			}
			float min = float.PositiveInfinity;
			float max = float.NegativeInfinity;
			for (int i = 0; i < 3; i++)
			{
				var p = points[i];
				bool pole = p.x * p.x + p.z * p.z < 1e-12f;
				float u = pole ? float.NaN : math.atan2(p.z, p.x) / (2f * math.PI) + 0.5f;
				uvs[i] = new Vector2(u, p.y);
				if (!pole)
				{
					min = math.min(min, u);
					max = math.max(max, u);
				}
			}
			float sum = 0f;
			int count = 0;
			for (int i = 0; i < 3; i++)
			{
				if (!math.isfinite(uvs[i].x))
				{
					continue;
				}
				if (max - min > 0.5f && uvs[i].x < 0.5f)
				{
					uvs[i].x += 1f;
				}
				sum += uvs[i].x;
				count++;
			}
			for (int i = 0; i < 3; i++)
			{
				if (!math.isfinite(uvs[i].x))
				{
					uvs[i].x = count == 0 ? 0f : sum / count;
				}
			}
		}
	}
}

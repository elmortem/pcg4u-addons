using System;
using Unity.Mathematics;
using UnityEngine;

namespace PCG.Geometry
{
	public static class GeometryOperations
	{
		public static GeometryMesh SetSurface(GeometryMesh source, GeometrySurface surface, GeometryWork work)
		{
			if (source == null || source.Count == 0)
			{
				return new GeometryMesh();
			}
			if (!Enum.IsDefined(typeof(GeometrySurface), surface))
			{
				throw new ArgumentException("Choose an existing geometry surface.");
			}
			work.Checkpoint();
			GeometryWork.CheckSize(source.Vertices.Length, source.Count);
			var result = new GeometryMesh
			{
				Vertices = (Vector3[])source.Vertices.Clone(),
				Uvs = (Vector2[])source.Uvs.Clone(),
				Triangles = (int[])source.Triangles.Clone()
			};
			work.Checkpoint();
			result.Attributes.Append(source.Attributes);
			result.Attributes.EnsureCount(result.Count);
			var values = result.Attributes.EnsureColumn<int>(GeometryMesh.Surface).Values;
			for (int i = 0; i < result.Count; i++)
			{
				work.Step();
				values[i] = (int)surface;
			}
			return result;
		}

		public static GeometryMesh Transform(GeometryMesh source, Vector3 position, Quaternion rotation,
			Vector3 scale, Vector3 pivot, GeometryWork work)
		{
			if (source == null || source.Count == 0)
			{
				return new GeometryMesh();
			}
			if (scale.x == 0f || scale.y == 0f || scale.z == 0f)
			{
				throw new ArgumentException("Scale factors must be nonzero.");
			}

			var result = new GeometryMesh
			{
				Vertices = new Vector3[source.Vertices.Length],
				Uvs = (Vector2[])source.Uvs.Clone(),
				Triangles = (int[])source.Triangles.Clone()
			};
			result.Attributes.Append(source.Attributes);
			for (int i = 0; i < result.Vertices.Length; i++)
			{
				work.Step();
				var p = position + pivot + rotation * Vector3.Scale(scale, source.Vertices[i] - pivot);
				if (!math.isfinite(p.x) || !math.isfinite(p.y) || !math.isfinite(p.z))
				{
					throw new ArgumentException("The transform produced a non-finite coordinate.");
				}
				result.Vertices[i] = p;
			}
			if (scale.x < 0f ^ scale.y < 0f ^ scale.z < 0f)
			{
				var indices = result.Triangles;
				for (int i = 0; i < indices.Length; i += 3)
				{
					work.Step();
					(indices[i + 1], indices[i + 2]) = (indices[i + 2], indices[i + 1]);
				}
			}
			return result;
		}

		public static GeometryMesh Merge(GeometryMesh[] meshes, GeometryWork work)
		{
			int vertexCount = 0;
			int indexCount = 0;
			foreach (var mesh in meshes)
			{
				work.Step();
				if (mesh == null)
				{
					continue;
				}
				GeometryWork.CheckSize((long)vertexCount + mesh.Vertices.Length, (long)indexCount / 3 + mesh.Count);
				vertexCount += mesh.Vertices.Length;
				indexCount += mesh.Triangles.Length;
			}
			var result = new GeometryMesh
			{
				Vertices = new Vector3[vertexCount],
				Uvs = new Vector2[vertexCount],
				Triangles = new int[indexCount]
			};
			int vertex = 0;
			int index = 0;
			foreach (var mesh in meshes)
			{
				if (mesh == null || mesh.Count == 0)
				{
					continue;
				}
				mesh.Vertices.CopyTo(result.Vertices, vertex);
				mesh.Uvs.CopyTo(result.Uvs, vertex);
				foreach (int local in mesh.Triangles)
				{
					work.Step();
					result.Triangles[index++] = vertex + local;
				}
				vertex += mesh.Vertices.Length;
				result.Attributes.Append(mesh.Attributes);
			}
			return result;
		}
	}
}

using System;
using System.Collections.Generic;
using PCG.Meshes;
using PCG.Utilities;
using Unity.Mathematics;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PCG.Geometry
{
	public sealed class SurfaceSnapshot
	{
		private readonly Vector3[] _vertices;
		private readonly int[][] _parts;
		private readonly float4x4 _matrix;

		public SurfaceSnapshot(GeometryMesh geometry, Mesh mesh, GeometrySurfaceInput source, float4x4 matrix)
		{
			_matrix = matrix;
			if (source == GeometrySurfaceInput.Mesh)
			{
				if (mesh == null)
				{
					throw new ArgumentException("Select a mesh or connect a mesh input.");
				}
				var captured = SegmentSource.Capture(mesh);
				_vertices = captured.Vertices;
				_parts = captured.Submeshes;
			}
			else if (source == GeometrySurfaceInput.Surface && geometry != null)
			{
				_vertices = geometry.Vertices;
				_parts = new[] { geometry.Triangles };
			}
			else
			{
				throw new ArgumentException("Connect a Geometry Mesh to Surface.");
			}
		}

		public static int Salt(Mesh mesh, Transform host)
		{
			int version = host != null ? host.localToWorldMatrix.GetHashCode() : 0;
			if (mesh == null)
			{
				return version;
			}
			return unchecked((version * 397 ^ PcgObjectIdentity.Get(mesh)) * 397 ^ PcgMeshContentVersion.Get(mesh));
		}

		public static void Collect(Mesh mesh, Transform host, List<Object> result)
		{
			if (host != null)
			{
				result.Add(host);
				result.Add(host.gameObject);
			}
			if (mesh != null)
			{
				result.Add(mesh);
			}
		}

		public IReadOnlyList<Vector3> LocalVertices => _vertices;

		public GeometryMesh World(GeometryWork work)
		{
			int count = 0;
			foreach (var part in _parts)
			{
				work.Step();
				if (part.Length % 3 != 0)
				{
					throw new ArgumentException("Each surface must contain complete triangles.");
				}
				count = checked(count + part.Length);
			}
			GeometryWork.CheckSize(_vertices.Length, count / 3);
			var vertices = new Vector3[_vertices.Length];
			for (int i = 0; i < vertices.Length; i++)
			{
				work.Step();
				var point = math.transform(_matrix, _vertices[i]);
				if (!math.all(math.isfinite(point)))
				{
					throw new ArgumentException($"Non-finite coordinate at vertex {i}.");
				}
				vertices[i] = point;
			}
			int[] triangles = _parts.Length == 1 ? _parts[0] : new int[count];
			int offset = 0;
			foreach (var part in _parts)
			{
				foreach (int index in part)
				{
					work.Step();
					if ((uint)index >= vertices.Length)
					{
						throw new ArgumentException($"Vertex index {index} is invalid at triangle {offset / 3}.");
					}
					if (_parts.Length != 1)
					{
						triangles[offset] = index;
					}
					offset++;
				}
			}
			return new GeometryMesh { Vertices = vertices, Triangles = triangles };
		}
	}
}

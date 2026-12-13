using System;
using Unity.Collections;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace PCG.Geometry
{
	public sealed class SegmentSource
	{
		internal readonly Vector3[] Vertices;
		internal readonly Vector2[] Uvs;
		internal readonly int[][] Submeshes;

		private SegmentSource(Mesh.MeshData data)
		{
			GeometryWork.CheckSize(data.vertexCount, 0);
			if (data.vertexCount == 0)
			{
				Vertices = Array.Empty<Vector3>();
				Submeshes = Array.Empty<int[]>();
				return;
			}
			using var positions = new NativeArray<Vector3>(data.vertexCount, Allocator.Temp);
			data.GetVertices(positions);
			Vertices = positions.ToArray();
			if (data.HasVertexAttribute(VertexAttribute.TexCoord0))
			{
				using var uv = new NativeArray<Vector2>(data.vertexCount, Allocator.Temp);
				data.GetUVs(0, uv);
				Uvs = uv.ToArray();
			}

			Submeshes = new int[data.subMeshCount][];
			long total = 0;
			for (int i = 0; i < Submeshes.Length; i++)
			{
				var sub = data.GetSubMesh(i);
				if (sub.topology != MeshTopology.Triangles || sub.indexCount % 3 != 0)
				{
					throw new ArgumentException("Use triangle submeshes for Mesh Along Spline.");
				}
				total += sub.indexCount / 3;
				GeometryWork.CheckSize(Vertices.Length, total);
				using var indices = new NativeArray<int>(sub.indexCount, Allocator.Temp);
				data.GetIndices(indices, i, true);
				Submeshes[i] = indices.ToArray();
			}
		}

		public static SegmentSource Capture(Mesh mesh)
		{
			using var source = MeshUtility.AcquireReadOnlyMeshData(mesh);
			return new SegmentSource(source[0]);
		}
	}
}

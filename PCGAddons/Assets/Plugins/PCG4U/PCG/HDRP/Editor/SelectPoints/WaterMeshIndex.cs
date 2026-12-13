using System;
using System.Collections.Generic;
using System.Threading;
using Unity.Mathematics;
using UnityEngine;

namespace PCG.SelectPoints
{
	internal sealed class WaterMeshIndex
	{
		private readonly float2 _min;
		private readonly float2 _max;
		private readonly WaterMeshIndex _left;
		private readonly WaterMeshIndex _right;
		private readonly List<WaterTriangle> _triangles;
		private readonly int _start;
		private readonly int _end;

		public static WaterMeshIndex Build(string address, List<(Vector3[] Vertices, int[] Indices, float4x4 Matrix)> geometry,
			float surfaceHeight, List<(float2 A, float2 B)> contour, out bool flatOnly, CancellationToken ct)
		{
			var triangles = new List<WaterTriangle>();
			flatOnly = false;
			foreach (var mesh in geometry)
			{
				var vertices = new float2[mesh.Vertices.Length];
				for (int i = 0; i < vertices.Length; i++)
				{
					ct.ThrowIfCancellationRequested();
					float3 world = math.transform(mesh.Matrix, mesh.Vertices[i]);
					if (!math.all(math.isfinite(world)))
					{
						throw new ArgumentException($"{address} Water Surface has an invalid vertex at {i}.");
					}
					flatOnly |= math.abs(world.y - surfaceHeight) > 0.001f;
					vertices[i] = world.xz;
				}
				var edges = new HashSet<(int, int)>();
				for (int i = 0; i < mesh.Indices.Length; i += 3)
				{
					ct.ThrowIfCancellationRequested();
					int a = mesh.Indices[i];
					int b = mesh.Indices[i + 1];
					int c = mesh.Indices[i + 2];
					var triangle = new WaterTriangle(vertices[a], vertices[b], vertices[c]);
					if (triangle.HasArea)
					{
						triangles.Add(triangle);
						Edge(edges, a, b);
						Edge(edges, b, c);
						Edge(edges, c, a);
					}
				}
				foreach (var (a, b) in edges)
				{
					contour.Add((vertices[a], vertices[b]));
				}
			}
			if (triangles.Count == 0)
			{
				throw new ArgumentException($"{address} Surface Meshes. No triangle has area in XZ. Use Masks for coverage.");
			}
			return new WaterMeshIndex(triangles, 0, triangles.Count, ct);
		}

		private static void Edge(HashSet<(int, int)> edges, int a, int b)
		{
			var edge = a < b ? (a, b) : (b, a);
			if (!edges.Add(edge))
			{
				edges.Remove(edge);
			}
		}

		private WaterMeshIndex(List<WaterTriangle> triangles, int start, int end, CancellationToken ct)
		{
			ct.ThrowIfCancellationRequested();
			_min = triangles[start].Min;
			_max = triangles[start].Max;
			for (int i = start + 1; i < end; i++)
			{
				_min = math.min(_min, triangles[i].Min);
				_max = math.max(_max, triangles[i].Max);
			}
			if (end - start <= 12)
			{
				_triangles = triangles;
				_start = start;
				_end = end;
				return;
			}
			float2 extent = _max - _min;
			int axis = extent.x > extent.y ? 0 : 1;
			float center = (_min[axis] + _max[axis]) * 0.5f;
			int middle = start;
			for (int i = start; i < end; i++)
			{
				var triangle = triangles[i];
				if ((triangle.Min[axis] + triangle.Max[axis]) * 0.5f < center)
				{
					triangles[i] = triangles[middle];
					triangles[middle++] = triangle;
				}
			}
			if (math.min(middle - start, end - middle) < (end - start) / 8)
			{
				middle = start + (end - start) / 2;
			}
			_left = new WaterMeshIndex(triangles, start, middle, ct);
			_right = new WaterMeshIndex(triangles, middle, end, ct);
		}

		public bool Contains(float2 point)
		{
			if (math.any(point < _min) || math.any(point > _max))
			{
				return false;
			}
			if (_left != null)
			{
				return _left.Contains(point) || _right.Contains(point);
			}
			for (int i = _start; i < _end; i++)
			{
				if (_triangles[i].Contains(point))
				{
					return true;
				}
			}
			return false;
		}
	}
}

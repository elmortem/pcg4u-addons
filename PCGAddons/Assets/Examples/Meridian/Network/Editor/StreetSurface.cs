using System;
using System.Collections.Generic;
using Clipper2ZLib;
using UnityEngine;

namespace PCG.Geometry.Examples
{
	internal sealed class StreetSurface
	{
		private readonly List<Vector3> _vertices = new();
		private readonly List<Vector2> _uvs = new();
		private readonly List<int> _triangles = new();
		private readonly List<int> _slots = new();
		private readonly GeometryWork _work;

		public StreetSurface(GeometryWork work)
		{
			_work = work;
		}

		public void Surface(Paths64 region, float y, int material)
		{
			if (region.Count == 0)
			{
				return;
			}
			var status = Clipper.Triangulate(region, out var triangles, false);
			if (status == TriangulateResult.noPolygons)
			{
				return;
			}
			if (status != TriangulateResult.success)
			{
				throw new ArgumentException($"Cannot triangulate street surface {material}. Separate adjacent street edges. {status}");
			}
			foreach (var tri in triangles)
			{
				_work.Step();
				var a = Vertex(tri[0], y);
				var b = Vertex(tri[1], y);
				var c = Vertex(tri[2], y);
				var direction = Vector3.Cross(b - a, c - a).y;
				if (Mathf.Abs(direction) < 1e-8f)
				{
					continue;
				}
				int index = _vertices.Count;
				Add(a);
				Add(b);
				Add(c);
				Face(index, index + 1, index + 2, material, direction < 0);
			}
		}

		public void Walls(Paths64 region, float bottom, float top)
		{
			foreach (var polygon in region)
			{
				for (int i = 0; i < polygon.Count; i++)
				{
					_work.Step();
					var a = Vertex(polygon[i], bottom);
					var b = Vertex(polygon[(i + 1) % polygon.Count], bottom);
					float length = Vector3.Distance(a, b);
					if (length < .0005f)
					{
						continue;
					}
					int index = _vertices.Count;
					_vertices.Add(a);
					_vertices.Add(b);
					_vertices.Add(new Vector3(b.x, top, b.z));
					_vertices.Add(new Vector3(a.x, top, a.z));
					_uvs.Add(new Vector2(0, bottom));
					_uvs.Add(new Vector2(length, bottom));
					_uvs.Add(new Vector2(length, top));
					_uvs.Add(new Vector2(0, top));
					Face(index, index + 1, index + 2, 7, true);
					Face(index, index + 2, index + 3, 7, true);
				}
			}
		}

		public GeometryMesh Finish()
		{
			var result = new GeometryMesh { Vertices = _vertices.ToArray(), Uvs = _uvs.ToArray(), Triangles = _triangles.ToArray() };
			result.Attributes.EnsureCount(result.Count);
			var slots = result.Attributes.EnsureColumn<int>(GeometryMesh.Surface).Values;
			for (int i = 0; i < _slots.Count; i++)
			{
				_work.Step();
				slots[i] = _slots[i];
			}
			return result;
		}

		private void Add(Vector3 point)
		{
			_vertices.Add(point);
			_uvs.Add(new Vector2(point.x, point.z));
		}

		private void Face(int a, int b, int c, int material, bool reverse)
		{
			GeometryWork.CheckSize(_vertices.Count, _slots.Count + 1);
			_triangles.Add(a);
			_triangles.Add(reverse ? c : b);
			_triangles.Add(reverse ? b : c);
			_slots.Add(material);
		}

		private static Vector3 Vertex(Point64 p, float y)
		{
			return new Vector3((float)(p.X / StreetShape.Units), y, (float)(p.Y / StreetShape.Units));
		}
	}
}

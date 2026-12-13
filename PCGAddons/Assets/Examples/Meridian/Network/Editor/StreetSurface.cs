using System;
using System.Collections.Generic;
using Clipper2ZLib;
using UnityEngine;
using Unity.Mathematics;

namespace PCG.Geometry.Examples
{
	internal sealed class StreetSurface
	{
		private readonly List<Vector3> _vertices = new();
		private readonly List<Vector2> _uvs = new();
		private readonly List<int> _triangles = new();
		private readonly List<int> _slots = new();
		private readonly GeometryWork _work;
		private readonly Paths64 _ramps = new();
		private readonly Paths64 _crossings = new();
		public readonly Paths64 Gardens = new();
		public readonly Paths64 Centerlines = new();

		public StreetSurface(GeometryWork work)
		{
			_work = work;
		}

		public void Grass(Paths64 region)
		{
			Gardens.AddRange(region);
		}

		public void Pavement(Paths64 blocks)
		{
			var slabs = StreetShape.Remove(blocks, _ramps);
			var grass = StreetShape.Intersection(Gardens, slabs);
			foreach (var group in StreetShape.Islands(slabs, grass))
			{
				Top(group, StreetShape.Paving, 6);
			}
			Surface(grass, StreetShape.Paving, 10);
			Walls(slabs, 0, StreetShape.Paving);
			var inner = StreetShape.Offset(blocks, -.22f);
			inner.AddRange(_ramps);
			foreach (var group in StreetShape.Islands(blocks, inner))
			{
				Top(group, StreetShape.Paving + .018f, 7);
				Walls(group, StreetShape.Paving, StreetShape.Paving + .018f);
			}
			var marking = StreetShape.Border(blocks, .38f);
			marking.AddRange(_crossings);
			foreach (var group in StreetShape.Islands(StreetShape.Border(blocks, .54f), marking))
			{
				Top(group, .009f, 8);
			}
			foreach (var group in StreetShape.Islands(Centerlines, _crossings))
			{
				Top(group, .01f, 9);
			}
		}

		public void Surface(Paths64 region, float y, int material)
		{
			if (region.Count >= 32)
			{
				foreach (var group in StreetShape.Islands(region))
				{
					Top(group, y, material);
				}
				return;
			}
			Top(region, y, material);
		}

		private void Top(Paths64 region, float y, int material)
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
			var shared = new Dictionary<Point64, int>();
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
				Face(Index(tri[0], a), Index(tri[1], b), Index(tri[2], c), material, direction < 0);
			}

			int Index(Point64 key, Vector3 position)
			{
				if (!shared.TryGetValue(key, out int index))
				{
					index = _vertices.Count;
					Add(position);
					shared.Add(key, index);
				}
				return index;
			}
		}

		public void Zebra(float2 start, float2 d, float2 along, float width, float depth, bool separate)
		{

			var end = start + d * width;
			_crossings.Add(StreetShape.Rectangle((start + end) * .5f, d * (.5f * width), along * 2.6f));
			Mouth(start, d);
			Mouth(end, -d);
			if (separate)
			{
				return;
			}
			int stripes = math.max(3, (int)math.floor((width - 3) / .8f));
			for (int i = 0; i < stripes; i++)
			{
				float t = 1.5f + (i + .5f) * (width - 3) / stripes;
				Paint(start + d * t, along * 1.8f, d * .21f);
			}
			Paint(start + d * (.25f * width) + along * 3.2f, along * .19f, d * (.25f * width - .6f));
			Paint(start + d * (.75f * width) - along * 3.2f, along * .19f, d * (.25f * width - .6f));

			void Mouth(float2 p, float2 outward)
			{
				var high = p - outward * depth;
				var lo = p + outward * .018f;
				var strip = StreetShape.Rectangle((lo + high) * .5f, outward * ((depth + .018f) * .5f), along * 2.55f);
				if (!Clipper.IsPositive(strip))
				{
					strip.Reverse();
				}
				_ramps.Add(strip);
				float head = StreetShape.Paving + .002f;
				Quad(high, lo, along * 1.85f, head, .01f, 7);
				for (int i = -1; i <= 1; i += 2)
				{
					var side = along * i;
					int n = _vertices.Count;
					Add(Point(high + side * 1.85f, head));
					Add(Point(high + side * 2.55f, head));
					Add(Point(lo + side * 2.55f, head));
					Add(Point(lo + side * 1.85f, .01f));
					bool reverse = outward.x * side.y < outward.y * side.x;
					Face(n, n + 1, n + 2, 7, reverse);
					Face(n, n + 2, n + 3, 7, reverse);
					int front = _vertices.Count;
					Add(Point(lo + side * 1.85f, .01f));
					Add(Point(lo + side * 2.55f, head));
					Add(Point(lo + side * 2.55f, .01f));
					Face(front, front + 1, front + 2, 7, reverse);
				}
				Quad(high + outward * (.6f * depth), high + outward * (.88f * depth), along * 1.74f,
					math.lerp(head, .01f, .6f) + .004f, math.lerp(head, .01f, .88f) + .004f, 9);
			}
		}

		public void Priority(float2 center, float2 direction, float radius)
		{
			var right = new float2(direction.y, -direction.x);
			for (int sign = -1; sign <= 1; sign += 2)
			{
				var along = direction * sign;
				var side = right * sign;
				var p = center - along * (radius + 2.8f) + side * radius * .5f;
				for (int j = -2; j <= 2; j++)
				{
					Paint(p + side * (radius * .16f * j), side * (radius * .055f), along * .14f);
				}
				p -= along * 2.1f;
				var tip = p - along * 2.3f;
				Paint(p, side * .92f, along * .106f);
				for (int j = -1; j <= 1; j += 2)
				{
					var mid = p + side * (.87f * j);
					var delta = (tip - mid) * .5f;
					Paint(mid + delta, delta, math.normalize(new float2(delta.y, -delta.x)) * .1f);
				}
			}
		}

		private static Vector3 Point(float2 point, float y)
		{
			return new Vector3(point.x, y, point.y);
		}

		public void Ramp(float2 center, float2 side, float2 along)
		{
			Quad(center + side * 13.3f, center + side * 24, along * 5.5f, .219f, .001f, 0);
		}

		public void Paint(float2 center, float2 x, float2 z)
		{
			Quad(center - x, center + x, z, .019f, .019f, 8);
		}

		private void Quad(float2 a, float2 b, float2 v, float low, float high, int material)
		{
			int n = _vertices.Count;
			Add(new Vector3(a.x - v.x, low, a.y - v.y));
			Add(new Vector3(a.x + v.x, low, a.y + v.y));
			Add(new Vector3(b.x + v.x, high, b.y + v.y));
			Add(new Vector3(b.x - v.x, high, b.y - v.y));
			bool reverse = (b.x - a.x) * v.y < (b.y - a.y) * v.x;
			Face(n, n + 1, n + 2, material, reverse);
			Face(n, n + 2, n + 3, material, reverse);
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

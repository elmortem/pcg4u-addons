using System;
using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;

namespace PCG.Geometry
{
	internal sealed class GeometryDraft
	{
		private readonly List<Vector3> _vertices = new();
		private readonly List<Vector2> _uvs = new();
		private readonly List<int> _indices = new();
		private readonly List<int> _surfaces = new();
		private readonly GeometryWork _work;

		public int FaceCount => _surfaces.Count;

		public GeometryDraft(GeometryWork work)
		{
			_work = work;
		}

		public GeometryMesh Finish()
		{
			var result = new GeometryMesh
			{
				Vertices = _vertices.ToArray(),
				Uvs = _uvs.ToArray(),
				Triangles = _indices.ToArray()
			};
			result.Attributes.EnsureCount(result.Count);
			var values = result.Attributes.EnsureColumn<int>(GeometryMesh.Surface).Values;
			for (int i = 0; i < _surfaces.Count; i++)
			{
				_work.Step();
				values[i] = _surfaces[i];
			}
			return result;
		}

		private int Add(Vector3 point, Vector2 uv)
		{
			GeometryWork.CheckSize(_vertices.Count + 1, _surfaces.Count);
			if (!math.isfinite(point.x) || !math.isfinite(point.y) || !math.isfinite(point.z)
				|| !math.isfinite(uv.x) || !math.isfinite(uv.y))
			{
				throw new ArgumentException("A generated coordinate is not finite.");
			}
			_vertices.Add(point);
			_uvs.Add(uv);
			return _vertices.Count - 1;
		}

		private void Triangle(int a, int b, int c, GeometrySurface surface, bool reverse)
		{
			_work.Step();
			GeometryWork.CheckSize(_vertices.Count, _surfaces.Count + 1);
			var normal = Vector3.Cross(_vertices[b] - _vertices[a], _vertices[c] - _vertices[a]);
			if (!math.isfinite(normal.sqrMagnitude) || normal.sqrMagnitude < 1e-24f)
			{
				throw new ArgumentException("Geometry contains a degenerate face. Check the section spacing and size.");
			}
			_indices.Add(a);
			_indices.Add(reverse ? c : b);
			_indices.Add(reverse ? b : c);
			_surfaces.Add((int)surface);
		}

		public void Face(Vector3 a, Vector3 b, Vector3 c, Vector2 u, Vector2 v, Vector2 w, GeometrySurface surface, bool reverse)
		{
			Triangle(Add(a, u), Add(b, v), Add(c, w), surface, reverse);
		}

		public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d,
			float u0, float u1, float v0, float v1, GeometrySurface surface, bool reverse = false)
		{
			int i = Add(a, new Vector2(u0, v0));
			int j = Add(b, new Vector2(u1, v0));
			if (!b.Equals(c))
			{
				int k = Add(c, new Vector2(u1, v1));
				Triangle(i, j, k, surface, reverse);
				if (!a.Equals(d) && !c.Equals(d))
				{
					Triangle(i, k, Add(d, new Vector2(u0, v1)), surface, reverse);
				}
			}
			else
			{
				Triangle(i, j, Add(d, new Vector2(u0, v1)), surface, reverse);
			}
		}

		public void Band(Vector2[] start, float z0, Vector2[] end, float z1,
			bool closed, GeometrySurface surface, bool reverse = false)
		{
			int edges = closed ? start.Length : start.Length - 1;
			for (int i = 0; i < edges; i++)
			{
				int j = (i + 1) % start.Length;
				Quad(At(start[i], z0), At(start[j], z0), At(end[j], z1), At(end[i], z1),
					(float)i / edges, (float)(i + 1) / edges, z0, z1, surface, reverse);
			}
		}

		public void Rim(Vector2[] outside, Vector2[] inside, float z, bool reverse)
		{
			for (int i = 0; i < outside.Length; i++)
			{
				int j = (i + 1) % outside.Length;
				int a = Add(At(outside[i], z), outside[i]);
				int b = Add(At(outside[j], z), outside[j]);
				int c = Add(At(inside[j], z), inside[j]);
				int d = Add(At(inside[i], z), inside[i]);
				Triangle(a, b, c, GeometrySurface.Cap, reverse);
				Triangle(a, c, d, GeometrySurface.Cap, reverse);
			}
		}

		public void PanelTriangle(Vector3 a, Vector3 b, Vector3 c, Vector2 u, Vector2 v, Vector2 w)
		{
			Triangle(Add(a, u), Add(b, v), Add(c, w), GeometrySurface.PanelTop, false);
		}

		public void CapTriangle(Vector2 a, Vector2 b, Vector2 c, float z, bool reverse)
		{
			Triangle(Add(At(a, z), a), Add(At(b, z), b), Add(At(c, z), c), GeometrySurface.Cap, reverse);
		}

		public void Cap(Vector2[] ring, float z, bool reverse, Vector3[] positions = null)
		{
			int offset = _vertices.Count;
			var remaining = new List<int>(ring.Length);
			for (int i = 0; i < ring.Length; i++)
			{
				_work.Step();
				Add(positions == null ? At(ring[i], z) : positions[i], ring[i]);
				remaining.Add(i);
			}

			int cursor = 0;
			int rejected = 0;
			while (remaining.Count >= 3)
			{
				int count = remaining.Count;
				cursor %= count;
				int a = remaining[(cursor + count - 1) % count];
				int b = remaining[cursor];
				int c = remaining[(cursor + 1) % count];
				if (!IsEar(ring, remaining, a, b, c))
				{
					if (++rejected >= count)
					{
						throw new ArgumentException("The cap cannot be triangulated. Check the outline and section alignment.");
					}
					cursor++;
					continue;
				}
				Triangle(offset + a, offset + b, offset + c, GeometrySurface.Cap, reverse);
				remaining.RemoveAt(cursor);
				rejected = 0;
			}
		}

		private bool IsEar(Vector2[] ring, List<int> indices, int a, int b, int c)
		{
			if (SectionMath.Cross(ring[a], ring[b], ring[c]) <= 1e-12)
			{
				return false;
			}
			foreach (int i in indices)
			{
				_work.Step();
				if (i == a || i == b || i == c)
				{
					continue;
				}
				if (SectionMath.Cross(ring[a], ring[b], ring[i]) >= 0
					&& SectionMath.Cross(ring[b], ring[c], ring[i]) >= 0
					&& SectionMath.Cross(ring[c], ring[a], ring[i]) >= 0)
				{
					return false;
				}
			}
			return true;
		}

		private static Vector3 At(Vector2 point, float z)
		{
			return new Vector3(point.x, point.y, z);
		}

		public void Plate(IReadOnlyList<Vector2> polygon, Vector2 center, Vector3 origin, Vector3 right,
			Vector3 up, Vector3 lift, float taper)
		{
			int first = _vertices.Count;
			for (int i = 0; i < polygon.Count; i++)
			{
				var top = Vector2.LerpUnclamped(polygon[i], center, taper);
				Add(origin + right * top.x + up * top.y + lift, top);
			}
			for (int i = 2; i < polygon.Count; i++)
			{
				Triangle(first, first + i - 1, first + i, GeometrySurface.PanelTop, false);
			}
			for (int i = 0; i < polygon.Count; i++)
			{
				int j = (i + 1) % polygon.Count;
				var a = origin + right * polygon[i].x + up * polygon[i].y;
				var b = origin + right * polygon[j].x + up * polygon[j].y;
				Quad(a, b, _vertices[first + j], _vertices[first + i], 0f, (b - a).magnitude, 0f, lift.magnitude,
					GeometrySurface.PanelEdge);
			}
		}
	}
}

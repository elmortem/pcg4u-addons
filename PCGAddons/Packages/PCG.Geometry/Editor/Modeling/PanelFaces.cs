using System;
using System.Collections.Generic;
using UnityEngine;

namespace PCG.Geometry
{
	internal static class PanelFaces
	{
		public static void Visit(GeometryMesh source, GeometryWork work,
			Action<int, Vector3, Vector3, Vector3, Vector3, List<Vector2>> visit)
		{
			var links = new Dictionary<(Vector3, Vector3), int>();
			var parents = new int[source.Count];
			var normals = new Vector3[source.Count];
			var surface = source.Attributes.GetColumn<int>(GeometryMesh.Surface);
			for (int i = 0; i < source.Count; i++)
			{
				work.Step();
				parents[i] = i;
				var a = Point(i, 0);
				var b = Point(i, 1);
				var c = Point(i, 2);
				var n = Vector3.Cross(b - a, c - a);
				if (n.sqrMagnitude < 1e-20f)
				{
					throw new ArgumentException("Panel surfaces must contain nondegenerate triangles.");
				}
				normals[i] = n / n.magnitude;
				Join(i, a, b);
				Join(i, b, c);
				Join(i, c, a);
			}
			var groups = new List<int>[source.Count];
			for (int i = 0; i < source.Count; i++)
			{
				work.Step();
				int root = Root(i);
				groups[root] ??= new List<int>();
				groups[root].Add(i);
			}

			for (int i = 0; i < groups.Length; i++)
			{
				work.Step();
				var group = groups[i];
				if (group == null)
				{
					continue;
				}
				Vector3 origin = Point(i, 0);
				var normal = normals[i];
				var right = Vector3.Cross(Math.Abs(normal.y) < 0.95f ? Vector3.up : Vector3.forward, normal).normalized;
				var up = Vector3.Cross(normal, right);
				var projected = new List<Vector2>(group.Count * 3);
				double area = 0;
				bool planar = true;
				foreach (int face in group)
				{
					work.Step();
					int first = projected.Count;
					for (int corner = 0; corner < 3; corner++)
					{
						var d = Point(face, corner) - origin;
						planar &= Math.Abs(Vector3.Dot(d, normal)) < 1e-5f;
						projected.Add(new Vector2(Vector3.Dot(d, right), Vector3.Dot(d, up)));
					}
					area += SectionMath.Cross(projected[first], projected[first + 1], projected[first + 2]) * 0.5;
				}
				if (planar)
				{
					var hull = PanelCut.Hull(projected, work);
					if (hull.Count >= 3 && Math.Abs(PanelCut.Area(hull) - area) <= area * 1e-5)
					{
						visit(i, origin, right, up, normal, hull);
						continue;
					}
				}
				foreach (int face in group)
				{
					work.Step();
					origin = Point(face, 0);
					var edge = Point(face, 1) - origin;
					right = edge / edge.magnitude;
					up = Vector3.Cross(normals[face], right);
					var delta = Point(face, 2) - origin;
					visit(face, origin, right, up, normals[face], new List<Vector2>
					{
						Vector2.zero,
						new(edge.magnitude, 0),
						new(Vector3.Dot(delta, right), Vector3.Dot(delta, up))
					});
				}
			}

			Vector3 Point(int face, int corner)
			{
				return source.Vertices[source.Triangles[face * 3 + corner]];
			}

			int Root(int face)
			{
				while (parents[face] != face)
				{
					parents[face] = parents[parents[face]];
					face = parents[face];
				}
				return face;
			}

			void Join(int face, Vector3 a, Vector3 b)
			{
				if (links.TryGetValue((b, a), out int other))
				{
					links.Remove((b, a));
					if (surface != null && surface.Values[face] != surface.Values[other])
					{
						return;
					}
					int first = Root(face);
					int second = Root(other);
					if (Vector3.Dot(normals[first], normals[second]) > 0.999999f)
					{
						parents[Math.Max(first, second)] = Math.Min(first, second);
					}
				}
				else
				{
					links[(a, b)] = face;
				}
			}
		}
	}
}

using System;
using System.Collections.Generic;
using Clipper2ZLib;
using PCG.Points;
using PCG.Utilities;
using Unity.Mathematics;
using UnityEngine;

namespace PCG.Geometry
{
	public static class PanelGrid
	{
		public static GeometryMesh Build(GeometryMesh source, Vector3 right, Vector2 size, Vector2 origin,
			float shift, float gap, float height, PcgPointCloud centers, GeometryWork work)
		{
			if (source == null || source.Count == 0)
			{
				return new GeometryMesh();
			}
			if (source.Count > 65536)
			{
				throw new ArgumentException("Use at most 65536 planar triangles. Apply the grid before subdivision.");
			}
			if (!math.isfinite(shift) || shift < 0f || shift > 1f || !math.isfinite(height) || height <= 0
				|| !math.isfinite(gap) || gap < 0 || gap >= Math.Min(size.x, size.y))
			{
				throw new ArgumentException("Use positive height, row shift from zero to one, and a nonnegative gap smaller than each cell dimension.");
			}

			Vector3 p0 = source.Vertices[source.Triangles[0]];
			var normal = Vector3.Cross(source.Vertices[source.Triangles[1]] - p0, source.Vertices[source.Triangles[2]] - p0);
			if (!math.isfinite(normal.sqrMagnitude) || normal.sqrMagnitude < 1e-20f)
			{
				throw new ArgumentException("Select a nondegenerate planar surface.");
			}
			normal /= normal.magnitude;
			right -= normal * Vector3.Dot(normal, right);
			if (!math.isfinite(right.sqrMagnitude) || right.sqrMagnitude <= 1e-10f)
			{
				throw new ArgumentException("The row direction must have a component along the surface.");
			}
			right.Normalize();
			var up = Vector3.Cross(normal, right);
			AngleUtility.FromQuaternion(quaternion.LookRotationSafe(-up, normal), out _, out var angle);
			var plane = normal * Vector3.Dot(normal, p0);
			var lift = normal * height;
			var triangles = new Paths64();
			for (int i = 0; i < source.Triangles.Length; i += 3)
			{
				work.Step();
				var triangle = new Path64(3);
				for (int j = 0; j < 3; j++)
				{
					var point = source.Vertices[source.Triangles[i + j]];
					if (Math.Abs(Vector3.Dot(point - p0, normal)) > 1e-5f)
					{
						throw new ArgumentException("Select coplanar faces before applying the panel grid.");
					}
					triangle.Add(PlanarRegion.Snap(new Vector2(Vector3.Dot(point, right), Vector3.Dot(point, up))));
				}
				if (Clipper.Area(triangle) <= 0)
				{
					throw new ArgumentException("Select faces with consistent winding and sufficient area for the grid precision.");
				}
				triangles.Add(triangle);
			}

			var draft = new GeometryDraft(work);
			var corners = new Vector2[4];
			var panels = new List<(int End, Vector2 Anchor, int Row, int Column, float Area)>();
			PanelGridClip.Visit(triangles, size, origin, shift, gap, Panel, Rectangle, work);
			work.Checkpoint();
			var mesh = draft.Finish();
			var ids = mesh.Attributes.EnsureColumn<int>("panelId").Values;
			var rows = mesh.Attributes.EnsureColumn<int>("panelRow").Values;
			var columns = mesh.Attributes.EnsureColumn<int>("panelColumn").Values;
			centers.Capacity = panels.Count;
			centers.Attributes.EnsureCount(panels.Count);
			var centerIds = centers.Attributes.EnsureColumn<int>("panelId").Values;
			var centerRows = centers.Attributes.EnsureColumn<int>("panelRow").Values;
			var centerColumns = centers.Attributes.EnsureColumn<int>("panelColumn").Values;
			var areas = centers.Attributes.EnsureColumn<float>("panelArea").Values;
			int first = 0;
			for (int i = 0; i < panels.Count; i++)
			{
				var part = panels[i];
				centers.Points.Add(new PointData
				{
					Position = Base(part.Anchor) + lift,
					Normal = normal,
					Angle = angle,
					Scale = 1,
					Density = 1
				});
				centerIds[i] = i;
				centerRows[i] = part.Row;
				centerColumns[i] = part.Column;
				areas[i] = part.Area;
				for (int j = first; j < part.End; j++)
				{
					work.Step();
					ids[j] = i;
					rows[j] = part.Row;
					columns[j] = part.Column;
				}
				first = part.End;
			}
			return mesh;

			Vector3 Base(Vector2 p)
			{
				return plane + right * p.x + up * p.y;
			}

			void Rectangle(Rect64 box, int row, int column)
			{
				var lo = PlanarRegion.Point(new Point64(box.left, box.top));
				var hi = PlanarRegion.Point(new Point64(box.right, box.bottom));
				var center = (lo + hi) * 0.5f;
				corners[0] = lo;
				corners[1] = new Vector2(hi.x, lo.y);
				corners[2] = hi;
				corners[3] = new Vector2(lo.x, hi.y);
				draft.Plate(corners, center, plane, right, up, lift, 0);
				panels.Add((draft.FaceCount, center, row, column, (hi.x - lo.x) * (hi.y - lo.y)));
			}

			void Panel(Paths64 paths, int row, int column)
			{
				var caps = PlanarRegion.Triangulate(paths, work);
				double area = 0;
				double maximum = 0;
				var fallback = Vector2.zero;
				var weighted = new double2(0);
				foreach (var face in caps)
				{
					var a = PlanarRegion.Point(face[0]);
					var b = PlanarRegion.Point(face[1]);
					var c = PlanarRegion.Point(face[2]);
					double weight = SectionMath.Cross(a, b, c) * 0.5;
					if (weight <= 0)
					{
						throw new ArgumentException("A clipped cell collapsed. Increase the grid size or move the grid origin.");
					}
					draft.PanelTriangle(Base(a) + lift, Base(b) + lift, Base(c) + lift, a, b, c);
					var center = (a + b + c) / 3f;
					weighted += new double2(center.x, center.y) * weight;
					area += weight;
					if (weight > maximum)
					{
						maximum = weight;
						fallback = center;
					}
				}

				var anchor = new Vector2((float)(weighted.x / area), (float)(weighted.y / area));
				var sample = PlanarRegion.Snap(anchor);
				for (int i = 0; i < paths.Count; i++)
				{
					var ring = paths[i];
					var expected = i == 0 ? PointInPolygonResult.IsInside : PointInPolygonResult.IsOutside;
					if (Clipper.PointInPolygon(sample, ring) != expected)
					{
						anchor = fallback;
					}
					for (int j = 0; j < ring.Count; j++)
					{
						var a = Base(PlanarRegion.Point(ring[j]));
						var b = Base(PlanarRegion.Point(ring[(j + 1) % ring.Count]));
						draft.Quad(a, b, b + lift, a + lift, 0f, (b - a).magnitude, 0f, height, GeometrySurface.PanelEdge);
					}
				}
				panels.Add((draft.FaceCount, anchor, row, column, (float)area));
			}
		}
	}
}

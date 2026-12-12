using System;
using System.Collections.Generic;
using Clipper2ZLib;
using Unity.Mathematics;
using UnityEngine;

namespace PCG.Geometry
{
	internal static class PlanarRegion
	{
		public const double Scale = 100000.0;

		public static Point64 Snap(Vector2 p)
		{
			if (!math.isfinite(p.x) || !math.isfinite(p.y) || Math.Abs(p.x) > 1e8f || Math.Abs(p.y) > 1e8f)
			{
				throw new ArgumentException("Keep planar coordinates within 100 million units of the origin.");
			}
			return new Point64(p.x * Scale, p.y * Scale);
		}

		public static Vector2 Point(Point64 point)
		{
			return new Vector2((float)(point.X / Scale), (float)(point.Y / Scale));
		}

		public static Paths64 Triangulate(Paths64 paths, GeometryWork work)
		{
			var seen = new HashSet<Vector2>();
			long faces = 0;
			for (int i = 0; i < paths.Count; i++)
			{
				work.Step();
				var path = Clipper.TrimCollinear(paths[i]);
				paths[i] = path;
				if (path.Count < 3)
				{
					throw new ArgumentException("The cut collapsed a boundary. Increase the clearance.");
				}
				faces += path.Count + (Clipper.IsPositive(path) ? -2 : 2);
				GeometryWork.CheckSize(faces * 3, faces);
				foreach (var p in path)
				{
					work.Step();
					if (!seen.Add(Point(p)))
					{
						throw new ArgumentException("Two boundaries touch at a point. Move or resize the cutter.");
					}
				}
			}
			work.Step();
			var status = Clipper.Triangulate(paths, out var caps);
			work.Step();
			if (status != TriangulateResult.success || caps.Count != faces)
			{
				throw new ArgumentException("The cut cannot be triangulated. Check for thin gaps and touching boundaries.");
			}
			return caps;
		}
	}
}

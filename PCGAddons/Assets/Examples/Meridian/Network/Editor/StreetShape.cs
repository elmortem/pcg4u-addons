using System;
using System.Collections.Generic;
using Clipper2ZLib;
using PCG.Polygons;
using Unity.Mathematics;

namespace PCG.Geometry.Examples
{
	internal static class StreetShape
	{
		public const double Units = 1000;
		public const float Paving = .142f;

		public static Point64 Point(float2 p)
		{
			return new Point64(p.x * Units, p.y * Units);
		}

		public static float2 Position(Point64 p)
		{
			return new float2((float)(p.X / Units), (float)(p.Y / Units));
		}

		public static float2[] Positions(Path64 path)
		{
			var vertices = new float2[path.Count];
			for (int i = 0; i < vertices.Length; i++)
			{
				vertices[i] = Position(path[i]);
			}
			return vertices;
		}

		public static Path64 Path(StreetLine line)
		{
			var path = new Path64(line.Vertices.Length);
			foreach (var p in line.Vertices)
			{
				path.Add(Point(p));
			}
			return Clipper.TrimCollinear(Clipper.StripDuplicates(path, line.Closed), !line.Closed);
		}

		public static Paths64 Buffer(StreetLine line, float radius)
		{
			return Clipper.InflatePaths(new Paths64 { Path(line) }, radius * Units, JoinType.Round, line.Closed ? EndType.Joined : EndType.Round, 2, 50);
		}

		public static Paths64 Offset(Paths64 region, float distance)
		{
			return Clipper.InflatePaths(region, distance * Units, JoinType.Round, EndType.Polygon, 2, 40);
		}

		public static Paths64 Border(Paths64 blocks, float distance)
		{
			return Clipper.InflatePaths(blocks, distance * Units, JoinType.Miter, EndType.Polygon);
		}

		public static Paths64 Overlaps(Paths64 regions)
		{
			var frame = Clipper.GetBounds(regions).AsPath();
			frame.Reverse();
			var subjects = new Paths64(regions) { frame };
			return Clipper.Union(subjects, FillRule.Positive);
		}

		public static Path64 Rectangle(float2 center, float2 x, float2 z)
		{
			return new Path64
			{
				Point(center - x - z), Point(center + x - z), Point(center + x + z), Point(center - x + z)
			};
		}

		public static Paths64 Intersection(Paths64 a, Paths64 b)
		{
			return Clipper.Intersect(a, b, FillRule.NonZero);
		}

		public static Paths64 Remove(Paths64 a, Paths64 b)
		{
			return Clipper.Difference(a, b, FillRule.NonZero);
		}

		public static List<Paths64> Islands(Paths64 region, Paths64 remove = null)
		{
			var tree = new PolyTree64();
			var clip = new Clipper64();
			clip.AddSubject(region);
			var type = ClipType.Union;
			if (remove != null)
			{
				type = ClipType.Difference;
				clip.AddClip(remove);
			}
			if (!clip.Execute(type, FillRule.NonZero, tree))
			{
				throw new ArgumentException("Cannot resolve the road outlines. Check the centerlines for coincident knots.");
			}
			var result = new List<Paths64>();
			Visit(tree);
			return result;

			void Visit(PolyPath64 parent)
			{
				for (int i = 0; i < parent.Count; i++)
				{
					var outer = parent[i];
					var island = new Paths64 { outer.Polygon };
					for (int j = 0; j < outer.Count; j++)
					{
						var hole = outer[j];
						island.Add(hole.Polygon);
						Visit(hole);
					}
					result.Add(island);
				}
			}
		}

		public static Polygon2D Polygon(Paths64 island)
		{
			var polygon = new Polygon2D { Outer = Positions(island[0]) };
			for (int i = 1; i < island.Count; i++)
			{
				polygon.Holes.Add(Positions(island[i]));
			}
			return polygon;
		}
	}
}

using System;
using System.Collections.Generic;
using Clipper2ZLib;
using UnityEngine;

namespace PCG.Geometry
{
	internal static class PanelGridClip
	{
		private const int MaxCells = 100000;
		private const int BatchSize = 512;

		public static void Visit(Paths64 triangles, Vector2 size, Vector2 origin, float shift, float gap,
			Action<Paths64, int, int> emit, Action<Rect64, int, int> rectangle, GeometryWork work)
		{
			var step = PlanarRegion.Snap(size);
			var start = PlanarRegion.Snap(origin);
			long spacing = (long)Math.Round(gap * PlanarRegion.Scale);
			if (step.X - spacing < 2 || step.Y - spacing < 2 || gap > 0 && spacing == 0)
			{
				throw new ArgumentException("The panel or gap is too small for the grid precision of 0.00001 units.");
			}
			long inset = spacing / 2;
			long shiftX = (long)Math.Round(shift * step.X);

			work.Checkpoint();
			var union = new Clipper64 { PreserveCollinear = false };
			union.AddSubject(triangles);
			var region = new Paths64();
			if (!union.Execute(ClipType.Union, FillRule.NonZero, region) || region.Count == 0)
			{
				throw new ArgumentException("Cannot recover a planar outline. Check face winding and scale.");
			}
			work.Checkpoint();
			var bounds = Clipper.GetBounds(region);
			int firstRow = Index(bounds.top - start.Y, step.Y);
			int lastRow = Index(bounds.bottom - start.Y - 1, step.Y);
			long columns = (bounds.right - bounds.left - 1) / step.X + 1;
			if (columns > MaxCells || columns * (lastRow - (long)firstRow + 1) > MaxCells)
			{
				throw new ArgumentException("The panel grid exceeds 100000 cells. Increase the cell size.");
			}

			bool rectangular = IsRectangle(region, bounds);
			var cells = new Paths64();
			int stride = spacing == 0 && !rectangular ? 2 : 1;
			int candidates = 0;
			for (int rowSet = 0; rowSet < stride; rowSet++)
			{
				for (int columnSet = 0; columnSet < stride; columnSet++)
				{
					for (int row = firstRow + rowSet; row <= lastRow; row += stride)
					{
						long y = start.Y + row * step.Y + inset;
						long x0 = start.X + (row % 2 == 0 ? 0 : shiftX);
						int first = Index(bounds.left - x0, step.X);
						int last = Index(bounds.right - x0 - 1, step.X);
						for (int col = first + columnSet; col <= last; col += stride)
						{
							work.Step();
							if (++candidates > MaxCells)
							{
								throw new ArgumentException("The panel grid exceeds 100000 cells. Increase the cell size.");
							}
							long x = x0 + col * step.X + inset;
							long x1 = x + step.X - spacing;
							long y1 = y + step.Y - spacing;
							if (rectangular)
							{
								var box = new Rect64(Math.Max(x, bounds.left), Math.Max(y, bounds.top),
									Math.Min(x1, bounds.right), Math.Min(y1, bounds.bottom));
								if (!box.IsEmpty())
								{
									rectangle(box, row, col);
								}
								continue;
							}
							cells.Add(new Path64(4) { new(x, y), new(x1, y), new(x1, y1), new(x, y1) });
							if (cells.Count >= BatchSize)
							{
								ClipBatch();
							}
						}
					}
					if (cells.Count > 0)
					{
						ClipBatch();
					}
				}
			}

			void ClipBatch()
			{
				work.Checkpoint();
				var clipper = new Clipper64 { PreserveCollinear = false };
				clipper.AddSubject(region);
				clipper.AddClip(cells);
				var tree = new PolyTree64();
				if (!clipper.Execute(ClipType.Intersection, FillRule.NonZero, tree))
				{
					throw new ArgumentException("The panel grid cannot be clipped to the surface.");
				}
				work.Checkpoint();
				cells.Clear();
				var queue = new Queue<PolyPath64>();
				queue.Enqueue(tree);
				while (queue.Count > 0)
				{
					var parent = queue.Dequeue();
					for (int i = 0; i < parent.Count; i++)
					{
						work.Step();
						var part = parent[i];
						var paths = new Paths64 { part.Polygon };
						for (int h = 0; h < part.Count; h++)
						{
							paths.Add(part[h].Polygon);
							if (part[h].Count > 0)
							{
								queue.Enqueue(part[h]);
							}
						}
						var box = Clipper.GetBounds(part.Polygon);
						int row = Index(box.top + (box.bottom - box.top) / 2 - start.Y, step.Y);
						long x0 = start.X + (row % 2 == 0 ? 0 : shiftX);
						int col = Index(box.left + (box.right - box.left) / 2 - x0, step.X);
						if (IsRectangle(paths, box))
						{
							rectangle(box, row, col);
						}
						else
						{
							emit(paths, row, col);
						}
					}
				}
			}
		}

		private static bool IsRectangle(Paths64 paths, Rect64 box)
		{
			if (paths.Count != 1 || paths[0].Count != 4)
			{
				return false;
			}
			foreach (var p in paths[0])
			{
				if ((p.X != box.left && p.X != box.right) || (p.Y != box.top && p.Y != box.bottom))
				{
					return false;
				}
			}
			return true;
		}

		private static int Index(long coordinate, long step)
		{
			double index = Math.Floor((double)coordinate / step);
			if (index < -1e9 || index > 1e9)
			{
				throw new ArgumentException("Move the grid origin closer to the surface.");
			}
			return (int)index;
		}
	}
}

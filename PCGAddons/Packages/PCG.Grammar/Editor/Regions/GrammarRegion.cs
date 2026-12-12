using System;
using System.Collections.Generic;
using System.Threading;
using PCG.Attributes;
using PCG.Points;
using PCG.Polygons;
using Unity.Mathematics;

namespace PCG.Grammar.Editors
{
	internal readonly struct GrammarRegion
	{
		public readonly RegionSet Set;
		public readonly int Row;
		public readonly int Index;
		public Polygon2D Polygon => Set.Regions[Row];

		private GrammarRegion(RegionSet set, int row, int index)
		{
			Set = set;
			Row = row;
			Index = index;
		}

		public static List<GrammarRegion> Collect(RegionSet[] sets, CancellationToken ct)
		{
			var inputs = new List<GrammarRegion>();
			foreach (var set in sets)
			{
				if (set == null)
				{
					continue;
				}
				for (int i = 0; i < set.Count; i++)
				{
					ct.ThrowIfCancellationRequested();
					inputs.Add(new GrammarRegion(set, i, inputs.Count));
				}
			}
			return inputs;
		}

		public int Append(PcgPointCloud points, PointData point, float3 size, int edge, bool copyEdge)
		{
			int index = points.Count;
			points.Points.Add(point);
			var attributes = points.Attributes;
			attributes.AppendRow(Set.Attributes, Row);
			if (copyEdge && Polygon.HasEdgeData())
			{
				foreach (var pair in Polygon.EdgeAttributes.Columns)
				{
					var column = attributes.AddColumn(pair.Key, pair.Value.Type);
					column.SetBoxed(index, pair.Value.GetBoxed(edge));
				}
			}
			attributes.Set("regionIndex", index, Index);
			attributes.Set("edgeIndex", index, edge);
			attributes.Set(PcgPointAttributes.BoundsExtents, index, size * 0.5f);
			attributes.Set(PcgPointAttributes.BoundsCenter, index, float3.zero);
			attributes.Set(PcgPointAttributes.Scale3, index, new float3(1f));
			return index;
		}
	}
}

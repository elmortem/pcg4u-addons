using System;

namespace PCG.Geometry
{
	public sealed class OptimizeGeometryNodeExecutor : GeometryProducer<OptimizeGeometryNode>
	{
		protected override Func<GeometryWork, GeometryMesh> Capture()
		{
			var source = GetInputValue(nameof(Data.Source), Data.Source);
			bool weld = GetInputValue(nameof(Data.Weld), Data.Weld);
			bool smooth = GetInputValue(nameof(Data.SmoothEdges), Data.SmoothEdges);
			bool duplicates = GetInputValue(nameof(Data.RemoveDuplicates), Data.RemoveDuplicates);
			var slots = GetInputValue(nameof(Data.Slots), Data.Slots).ToArray();
			int columns = GetInputValue(nameof(Data.Columns), Data.Columns);
			int rows = GetInputValue(nameof(Data.Rows), Data.Rows);
			float padding = GetInputValue(nameof(Data.Padding), Data.Padding);
			return work => GeometryOptimization.Build(source, weld, smooth, duplicates, slots, columns, rows, padding, work);
		}
	}
}

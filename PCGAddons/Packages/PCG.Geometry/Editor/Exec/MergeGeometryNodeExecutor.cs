using System;

namespace PCG.Geometry
{
	public sealed class MergeGeometryNodeExecutor : GeometryProducer<MergeGeometryNode>
	{
		protected override Func<GeometryWork, GeometryMesh> Capture()
		{
			var sources = GetInputValues<GeometryMesh>(nameof(Data.Sources));
			return work => GeometryOperations.Merge(sources, work);
		}
	}
}

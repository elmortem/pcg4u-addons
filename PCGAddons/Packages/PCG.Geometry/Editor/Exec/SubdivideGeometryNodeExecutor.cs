using System;

namespace PCG.Geometry
{
	public sealed class SubdivideGeometryNodeExecutor : GeometryProducer<SubdivideGeometryNode>
	{
		protected override Func<GeometryWork, GeometryMesh> Capture()
		{
			var source = GetInputValue(nameof(Data.Source), Data.Source);
			int levels = GetInputValue(nameof(Data.Levels), Data.Levels);
			return work => FaceOperations.Subdivide(source, levels, work);
		}
	}
}

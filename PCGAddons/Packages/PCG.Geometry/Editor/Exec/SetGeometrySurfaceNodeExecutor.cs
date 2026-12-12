using System;

namespace PCG.Geometry
{
	public sealed class SetGeometrySurfaceNodeExecutor : GeometryProducer<SetGeometrySurfaceNode>
	{
		protected override Func<GeometryWork, GeometryMesh> Capture()
		{
			var source = GetInputValue(nameof(Data.Source), Data.Source);
			var surface = Data.Surface;
			return work => GeometryOperations.SetSurface(source, surface, work);
		}
	}
}

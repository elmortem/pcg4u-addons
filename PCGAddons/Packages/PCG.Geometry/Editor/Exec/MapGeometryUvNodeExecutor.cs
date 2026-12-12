using System;

namespace PCG.Geometry
{
	public sealed class MapGeometryUvNodeExecutor : GeometryProducer<MapGeometryUvNode>
	{
		protected override Func<GeometryWork, GeometryMesh> Capture()
		{
			var source = GetInputValue(nameof(Data.Source), Data.Source);
			var mode = Data.Mode;
			var origin = GetInputValue(nameof(Data.Origin), Data.Origin);
			var scale = GetInputValue(nameof(Data.Scale), Data.Scale);
			float rotation = GetInputValue(nameof(Data.Rotation), Data.Rotation);
			var offset = GetInputValue(nameof(Data.Offset), Data.Offset);
			return work => GeometryUvMapping.Map(source, mode, origin, scale, rotation, offset, work);
		}
	}
}

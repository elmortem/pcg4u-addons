using System;

namespace PCG.Geometry
{
	public sealed class HeightPatchNodeExecutor : GeometryProducer<HeightPatchNode>
	{
		protected override Func<GeometryWork, GeometryMesh> Capture()
		{
			var center = GetInputValue(nameof(Data.Center), Data.Center);
			var size = GetInputValue(nameof(Data.Size), Data.Size);
			int resolution = GetInputValue(nameof(Data.Resolution), Data.Resolution);
			int seed = GetInputValue(nameof(Data.Seed), Data.Seed);
			var layers = GetInputValue(nameof(Data.Layers), Data.Layers).ToArray();
			return work => HeightPatch.Build(center, size, resolution, seed, layers, work);
		}
	}
}
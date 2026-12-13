using System;

namespace PCG.Geometry
{
	public sealed class RadialProfilesNodeExecutor : GeometryProducer<RadialProfilesNode>
	{
		protected override Func<GeometryWork, GeometryMesh> Capture()
		{
			int seed = GetInputValue(nameof(Data.Seed), Data.Seed);
			int count = GetInputValue(nameof(Data.Count), Data.Count);
			var center = GetInputValue(nameof(Data.Center), Data.Center);
			float radius = GetInputValue(nameof(Data.Radius), Data.Radius);
			float height = GetInputValue(nameof(Data.Height), Data.Height);
			float spread = GetInputValue(nameof(Data.Spread), Data.Spread);
			float droop = GetInputValue(nameof(Data.Droop), Data.Droop);
			float variation = GetInputValue(nameof(Data.Variation), Data.Variation);
			float scale = GetInputValue(nameof(Data.Scale), Data.Scale);
			var bands = GetInputValue(nameof(Data.Bands), Data.Bands).ToArray();
			return work => RadialProfiles.Build(seed, count, center, radius, height, spread, droop, variation, scale, bands, work);
		}
	}
}

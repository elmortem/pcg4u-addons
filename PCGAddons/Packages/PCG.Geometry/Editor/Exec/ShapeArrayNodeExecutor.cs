using System;

namespace PCG.Geometry
{
	public sealed class ShapeArrayNodeExecutor : GeometryProducer<ShapeArrayNode>
	{
		private const int TopologyVersion = 2;

		public override int GetVersionSalt()
		{
			return unchecked(base.GetVersionSalt() * 397 ^ TopologyVersion);
		}

		protected override Func<GeometryWork, GeometryMesh> Capture()
		{
			var shapes = GetInputValue(nameof(Data.Shapes), Data.Shapes).ToArray();
			int seed = GetInputValue(nameof(Data.Seed), Data.Seed);
			float scale = GetInputValue(nameof(Data.Scale), Data.Scale);
			int sides = GetInputValue(nameof(Data.Segments), Data.Segments);
			return work => ShapeArrays.Build(shapes, scale, seed, sides, work);
		}
	}
}

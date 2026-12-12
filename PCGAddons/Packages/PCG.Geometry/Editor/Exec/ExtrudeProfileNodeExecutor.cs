using System;

namespace PCG.Geometry
{
	public sealed class ExtrudeProfileNodeExecutor : GeometryProducer<ExtrudeProfileNode>
	{
		protected override Func<GeometryWork, GeometryMesh> Capture()
		{
			var profile = GetInputValue(nameof(Data.Profile), Data.Profile);
			float depth = GetInputValue(nameof(Data.Depth), Data.Depth);
			float thickness = GetInputValue(nameof(Data.Thickness), Data.Thickness);
			float bevel = GetInputValue(nameof(Data.Bevel), Data.Bevel);
			int steps = GetInputValue(nameof(Data.BevelSteps), Data.BevelSteps);
			bool caps = GetInputValue(nameof(Data.Caps), Data.Caps);
			return work => ProfileSolids.Extrude(profile, depth, thickness, bevel, steps, caps, work);
		}
	}
}

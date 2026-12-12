using System;

namespace PCG.Geometry
{
	public sealed class RevolveProfileNodeExecutor : GeometryProducer<RevolveProfileNode>
	{
		protected override Func<GeometryWork, GeometryMesh> Capture()
		{
			var profile = GetInputValue(nameof(Data.Profile), Data.Profile);
			float offset = GetInputValue(nameof(Data.RadiusOffset), Data.RadiusOffset);
			int segments = GetInputValue(nameof(Data.Segments), Data.Segments);
			bool caps = GetInputValue(nameof(Data.Caps), Data.Caps);
			return work => ProfileSolids.Revolve(profile, offset, segments, caps, work);
		}
	}
}

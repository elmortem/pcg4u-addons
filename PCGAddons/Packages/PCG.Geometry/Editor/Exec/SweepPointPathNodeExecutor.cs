using System;

namespace PCG.Geometry
{
	public sealed class SweepPointPathNodeExecutor : GeometryProducer<SweepPointPathNode>
	{
		protected override Func<GeometryWork, GeometryMesh> Capture()
		{
			var profile = GetInputValue(nameof(Data.Profile), Data.Profile);
			var path = GetInputValue(nameof(Data.Path), Data.Path);
			var up = GetInputValue(nameof(Data.Up), Data.Up);
			bool closed = GetInputValue(nameof(Data.ClosePath), Data.ClosePath);
			bool caps = GetInputValue(nameof(Data.CapEnds), Data.CapEnds);
			bool miter = GetInputValue(nameof(Data.Miter), Data.Miter);
			bool scale = GetInputValue(nameof(Data.PointScale), Data.PointScale);
			float roll = GetInputValue(nameof(Data.Roll), Data.Roll);
			float twist = GetInputValue(nameof(Data.Twist), Data.Twist);
			return work => PointPathSweep.Build(profile, path, up, closed, caps, miter, scale, roll, twist, work);
		}
	}
}

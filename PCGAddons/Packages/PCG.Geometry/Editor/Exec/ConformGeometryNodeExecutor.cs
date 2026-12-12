using System;

namespace PCG.Geometry
{
	public sealed class ConformGeometryNodeExecutor : GeometryProducer<ConformGeometryNode>
	{
		protected override Func<GeometryWork, GeometryMesh> Capture()
		{
			var source = GetInputValue(nameof(Data.Source), Data.Source);
			var target = GetInputValue(nameof(Data.Target), Data.Target);
			var axis = GetInputValue(nameof(Data.Axis), Data.Axis);
			var origin = GetInputValue(nameof(Data.Origin), Data.Origin);
			float offset = GetInputValue(nameof(Data.Offset), Data.Offset);
			float strength = GetInputValue(nameof(Data.Strength), Data.Strength);
			bool keep = GetInputValue(nameof(Data.KeepOutside), Data.KeepOutside);
			return work => GeometryConform.Apply(source, target, axis, origin, offset, strength, keep, work);
		}
	}
}

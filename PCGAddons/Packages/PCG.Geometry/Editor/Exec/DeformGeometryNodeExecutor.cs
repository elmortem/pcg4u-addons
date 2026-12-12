using System;

namespace PCG.Geometry
{
	public sealed class DeformGeometryNodeExecutor : GeometryProducer<DeformGeometryNode>
	{
		protected override Func<GeometryWork, GeometryMesh> Capture()
		{
			var source = GetInputValue(nameof(Data.Source), Data.Source);
			var axis = GetInputValue(nameof(Data.Axis), Data.Axis);
			var pivot = GetInputValue(nameof(Data.Pivot), Data.Pivot);
			float scale = GetInputValue(nameof(Data.EndScale), Data.EndScale);
			float twist = GetInputValue(nameof(Data.Twist), Data.Twist);
			var offset = GetInputValue(nameof(Data.EndOffset), Data.EndOffset);
			float bend = GetInputValue(nameof(Data.Bend), Data.Bend);
			var direction = GetInputValue(nameof(Data.BendDirection), Data.BendDirection);
			return work => GeometryDeformation.Apply(source, axis, pivot, scale, twist, offset, bend, direction, work);
		}
	}
}

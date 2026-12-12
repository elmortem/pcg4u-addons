using System;
using UnityEngine;

namespace PCG.Geometry
{
	public sealed class TransformGeometryNodeExecutor : GeometryProducer<TransformGeometryNode>
	{
		protected override Func<GeometryWork, GeometryMesh> Capture()
		{
			var source = GetInputValue(nameof(Data.Source), Data.Source);
			var position = GetInputValue(nameof(Data.Position), Data.Position);
			var rotation = Quaternion.Euler(GetInputValue(nameof(Data.Rotation), Data.Rotation));
			var scale = GetInputValue(nameof(Data.Scale), Data.Scale);
			var pivot = GetInputValue(nameof(Data.Pivot), Data.Pivot);
			return work => GeometryOperations.Transform(source, position, rotation, scale, pivot, work);
		}
	}
}

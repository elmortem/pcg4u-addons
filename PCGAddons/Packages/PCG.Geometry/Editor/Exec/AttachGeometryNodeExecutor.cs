using System;

namespace PCG.Geometry
{
	public sealed class AttachGeometryNodeExecutor : GeometryProducer<AttachGeometryNode>
	{
		protected override Func<GeometryWork, GeometryMesh> Capture()
		{
			var source = GetInputValue(nameof(Data.Source), Data.Source);
			var points = GetInputValue(nameof(Data.Points), Data.Points);
			var pivot = GetInputValue(nameof(Data.Pivot), Data.Pivot);
			string pointId = GetInputValue(nameof(Data.PointId), Data.PointId);
			string faceId = GetInputValue(nameof(Data.FaceId), Data.FaceId);
			return work => GeometryAttachment.Build(source, points, pivot, pointId, faceId, work);
		}
	}
}

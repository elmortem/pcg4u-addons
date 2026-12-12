using System;
using PCG.GraphModel;
using UnityEngine;

namespace PCG.Geometry
{
	[Serializable]
	[PcgNodeInfo("Scale, rotate and translate geometry around a pivot. Reflections preserve surface orientation.",
		DisplayName = "Transform Geometry",
		Category = "Geometry",
		Tags = new[] { "geometry", "transform", "geometry" })]
	public sealed class TransformGeometryNode : PcgPreviewNode
	{
		[Input(Backing = PcgShowBackingValue.Never, Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Geometry to transform.")]
		public GeometryMesh Source;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Translation after rotation.")]
		public Vector3 Position;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Euler angles in degrees.")]
		public Vector3 Rotation;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Set nonzero scale factors. Use negative values for a reflection.")]
		public Vector3 Scale = Vector3.one;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Center of rotation and scale in source space.")]
		public Vector3 Pivot;

		[Output]
		[PcgMemberInfo("Transformed copy of the input geometry.")]
		public GeometryMesh Geometry => default;
	}
}

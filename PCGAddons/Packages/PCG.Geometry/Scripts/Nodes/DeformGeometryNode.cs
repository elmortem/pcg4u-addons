using System;
using PCG.GraphModel;
using UnityEngine;

namespace PCG.Geometry
{
	[Serializable]
	[PcgNodeInfo("Taper, twist, shear and bend a mesh along an axis. Subdivide first to control resolution.",
		DisplayName = "Deform Geometry",
		Category = "Geometry",
		Tags = new[] { "geometry", "deform", "mesh" })]
	public sealed class DeformGeometryNode : PcgPreviewNode
	{
		[Input(Backing = PcgShowBackingValue.Never, Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Input mesh data.")]
		public GeometryMesh Source;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Axis from the fixed end to the moving end of the shape.")]
		public Vector3 Axis = Vector3.up;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Point on the deformation axis in mesh coordinates.")]
		public Vector3 Pivot;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Positive radial scale at the moving end.")]
		public float EndScale = 1f;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Twist angle in degrees at the moving end.")]
		public float Twist;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Move the end in the plane normal to Axis before bending.")]
		public Vector3 EndOffset;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Total arc angle in degrees. Positive angles bend towards BendDirection.")]
		public float Bend;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Direction of positive curvature. This direction cannot be parallel to Axis when Bend is nonzero.")]
		public Vector3 BendDirection = Vector3.right;

		[Output]
		[PcgMemberInfo("Resulting mesh data.")]
		public GeometryMesh Geometry => default;
	}
}

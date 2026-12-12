using System;
using PCG.GraphModel;
using UnityEngine;

namespace PCG.Geometry
{
	[Serializable]
	[PcgNodeInfo("Move a mesh onto a support surface. Retain its relief and thickness along the projection axis.",
		DisplayName = "Conform Geometry",
		Category = "Geometry",
		Tags = new[] { "geometry", "conform", "project", "deform", "surface" })]
	public sealed class ConformGeometryNode : PcgPreviewNode
	{
		[Input(Backing = PcgShowBackingValue.Never, Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Connect the detail mesh. Subdivide it first to follow curved surfaces.")]
		public GeometryMesh Source;

		[Input(Backing = PcgShowBackingValue.Never, Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Connect the support mesh. Each vertex samples the outermost layer along Axis.")]
		public GeometryMesh Target;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Point away from the support. Reverse this direction to use the opposite side.")]
		public Vector3 Axis = Vector3.forward;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Point on the source plane that must touch the support.")]
		public Vector3 Origin;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Add this distance along Axis after sampling the support.")]
		public float Offset;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Blend from the original mesh at zero to full displacement at one.")]
		public float Strength = 1f;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Keep vertices that miss the support in place. Disable to report a missed projection.")]
		public bool KeepOutside;

		[Output]
		[PcgMemberInfo("Mesh with the source topology, UVs and triangle attributes.")]
		public GeometryMesh Geometry => default;
	}
}

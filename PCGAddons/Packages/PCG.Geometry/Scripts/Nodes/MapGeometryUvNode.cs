using System;
using PCG.GraphModel;
using UnityEngine;

namespace PCG.Geometry
{
	[Serializable]
	[PcgNodeInfo("Project or transform texture coordinates. Retain face attributes and split projection seams.",
		DisplayName = "Map Geometry UV",
		Category = "Geometry",
		Tags = new[] { "geometry", "map", "mesh" })]
	public sealed class MapGeometryUvNode : PcgPreviewNode
	{
		[Input(Backing = PcgShowBackingValue.Never, Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Input mesh data.")]
		public GeometryMesh Source;

		[NodeEnum]
		[PcgMemberInfo("Select the projection. Existing transforms the input UVs. Cylinder maps a full turn around Y to one U unit.")]
		public GeometryUvMode Mode;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Origin of the projection in mesh coordinates.")]
		public Vector3 Origin;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Multiply projected U and V by these factors.")]
		public Vector2 Scale = Vector2.one;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Rotate UV coordinates by this angle in degrees.")]
		public float Rotation;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Translate UV coordinates after scale and rotation.")]
		public Vector2 Offset;

		[Output]
		[PcgMemberInfo("Resulting mesh data.")]
		public GeometryMesh Geometry => default;
	}
}

using System;
using PCG.GraphModel;
using UnityEngine;

namespace PCG.Geometry
{
	[Serializable]
	[PcgNodeInfo("Split geometry by surface type, face direction and triangle area.",
		DisplayName = "Select Geometry Faces",
		Category = "Geometry",
		Tags = new[] { "geometry", "select", "mesh" })]
	public sealed class SelectGeometryFacesNode : PcgPreviewNode
	{
		[Input(Backing = PcgShowBackingValue.Never, Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Input mesh data.")]
		public GeometryMesh Source;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Set -1 for all surfaces or enter the integer surface attribute to include.")]
		public int Surface = -1;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Reference direction for the face normal test.")]
		public Vector3 Direction = Vector3.up;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Maximum angle in degrees from Direction. Set 180 to disable this filter.")]
		public float MaxAngle = 180f;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Minimum triangle area in square units.")]
		public float MinArea;

		[Output]
		[PcgMemberInfo("All triangles that fail at least one filter.")]
		public GeometryMesh Remainder => default;

		[Output]
		[PcgMemberInfo("Triangles that pass all filters.")]
		public GeometryMesh Geometry => default;
	}
}

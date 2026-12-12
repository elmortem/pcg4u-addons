using System;
using PCG.GraphModel;
using PCG.Points;
using UnityEngine;

namespace PCG.Geometry
{
	[Serializable]
	[PcgNodeInfo("Copy a detail to each point and return a single editable mesh. Use local Y along the point normal.",
		DisplayName = "Attach Geometry",
		Category = "Geometry",
		Tags = new[] { "geometry", "attach", "panel", "repeat", "assembly" })]
	public sealed class AttachGeometryNode : PcgPreviewNode
	{
		[Input(Backing = PcgShowBackingValue.Never, Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Mesh to copy in local space.")]
		public GeometryMesh Source;

		[Input(Backing = PcgShowBackingValue.Never, Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Use point positions, rotations, uniform scale and Scale3. Connect panel centers or any point cloud.")]
		public PcgPointCloud Points;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Place this point of the local mesh at each attachment.")]
		public Vector3 Pivot;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Name an integer point attribute such as panelId. Leave it empty to use the point index.")]
		public string PointId = "";

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Store the point ID in this new integer face attribute. Leave it empty to omit the ID.")]
		public string FaceId = "sourcePoint";

		[Output]
		[PcgMemberInfo("All copies in point order with UVs, face attributes and optional attachment IDs.")]
		public GeometryMesh Geometry => default;
	}
}

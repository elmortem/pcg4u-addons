using System;
using PCG.GraphModel;
using PCG.Points;
using PCG.Sweep;
using UnityEngine;

namespace PCG.Geometry
{
	[Serializable]
	[PcgNodeInfo("Carry a profile along points in order. Use straight joints, variable scale and a continuous frame.",
		DisplayName = "Sweep Point Path",
		Category = "Geometry",
		Tags = new[] { "geometry", "sweep", "path", "rail", "frame" })]
	public sealed class SweepPointPathNode : PcgPreviewNode
	{
		[Input(Backing = PcgShowBackingValue.Never, Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Connect a closed section for a tube or an open section for a sheet.")]
		public SweepProfile Profile;

		[Input(Backing = PcgShowBackingValue.Never, Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Connect an ordered point cloud in mesh coordinates. Omit the repeated endpoint for a loop.")]
		public PcgPointCloud Path;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Choose the initial profile Y direction. It must have a component across the path.")]
		public Vector3 Up = Vector3.up;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Join the last point to the first and distribute the frame correction over the loop.")]
		public bool ClosePath;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Close both ends of an open path with a closed profile.")]
		public bool CapEnds = true;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Extend the profile across the bisector of each turn to retain its width.")]
		public bool Miter = true;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Multiply each section by the point scale and the X and Y components of Scale3.")]
		public bool PointScale;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Rotate the initial section in degrees around the path tangent.")]
		public float Roll;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Add this rotation in degrees over the total path length. Use whole turns on a loop.")]
		public float Twist;

		[Output]
		[PcgMemberInfo("Swept mesh with distance UVs and pathSegment and profileEdge face attributes.")]
		public GeometryMesh Geometry => default;
	}
}

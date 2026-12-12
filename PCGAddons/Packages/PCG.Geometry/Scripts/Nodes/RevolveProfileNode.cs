using System;
using PCG.GraphModel;
using PCG.Sweep;

namespace PCG.Geometry
{
	[Serializable]
	[PcgNodeInfo("Rotate a radius and height profile around Y.",
		DisplayName = "Revolve Profile",
		Category = "Geometry",
		Tags = new[] { "geometry", "revolve", "profile" })]
	public sealed class RevolveProfileNode : PcgPreviewNode
	{
		[Input(Backing = PcgShowBackingValue.Never, Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("X gives the radius and Y gives the height. A closed contour creates a hollow solid.")]
		public SweepProfile Profile;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Add this distance to each profile radius. All resulting radii must be nonnegative.")]
		public float RadiusOffset;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Number of angular segments in a full turn. Use at least three.")]
		public int Segments = 32;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Connect the ends of an open profile to the rotation axis.")]
		public bool Caps = true;

		[Output]
		[PcgMemberInfo("Surface of revolution.")]
		public GeometryMesh Geometry => default;
	}
}

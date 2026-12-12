using System;
using PCG.GraphModel;
using PCG.Sweep;

namespace PCG.Geometry
{
	[Serializable]
	[PcgNodeInfo("Extrude a closed profile along Z. Set wall thickness to create a hollow section.",
		DisplayName = "Extrude Profile",
		Category = "Geometry",
		Tags = new[] { "geometry", "extrude", "profile" })]
	public sealed class ExtrudeProfileNode : PcgPreviewNode
	{
		[Input(Backing = PcgShowBackingValue.Never, Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Connect a closed profile from Sweep or Geometry Section.")]
		public SweepProfile Profile;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Distance between the two end planes. The center is at Z = 0.")]
		public float Depth = 1f;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Set a positive wall thickness for a through hole. Zero gives a solid.")]
		public float Thickness;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Cut both rims by this distance. The cut must fit the depth and wall.")]
		public float Bevel;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Use one step for a flat bevel or several for a round bevel.")]
		public int BevelSteps = 1;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Close both ends. On a hollow extrusion, close only the annular rim.")]
		public bool Caps = true;

		[Output]
		[PcgMemberInfo("Extruded mesh data.")]
		public GeometryMesh Geometry => default;
	}
}

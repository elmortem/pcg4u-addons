using System;
using PCG.GraphModel;
using PCG.Sweep;
using UnityEngine;

namespace PCG.Geometry
{
	[Serializable]
	[PcgNodeInfo("Trace a circular or elliptical arc. Extend both ends to make straight legs.",
		DisplayName = "Arc Profile",
		Category = "Geometry",
		Tags = new[] { "geometry", "arc", "profile", "ellipse" })]
	public sealed class ArcProfileNode : PcgPreviewNode
	{
		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Locate the center of the ellipse in XY.")]
		public Vector2 Center;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Set positive horizontal and vertical radii.")]
		public Vector2 Radii = Vector2.one;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Set the start angle in degrees from positive X.")]
		public float Start;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Use positive degrees for counterclockwise motion. A full turn closes the outline.")]
		public float Sweep = 180f;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Set the number of straight segments along the arc.")]
		public int Segments = 16;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Add this offset to both ends of a partial arc to form two straight legs.")]
		public Vector2 Extension;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Join both ends of a partial arc with a straight edge.")]
		public bool Closed = true;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Place the section at this Z coordinate.")]
		public float Station;

		[Output]
		[PcgMemberInfo("Use this outline for a sweep, solid or opening.")]
		public SweepProfile Profile => default;

		[Output]
		[PcgMemberInfo("Use this section as a loft station.")]
		public GeometrySection Section => default;
	}
}

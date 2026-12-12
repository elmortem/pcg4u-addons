using System;
using System.Collections.Generic;
using PCG.GraphModel;
using PCG.Sweep;
using UnityEngine;

namespace PCG.Geometry
{
	[Serializable]
	[PcgNodeInfo("Build a section in an XY plane. Reuse it as a sweep profile or a loft station.",
		DisplayName = "Geometry Section",
		Category = "Geometry",
		Tags = new[] { "geometry", "profile", "section" })]
	public sealed class GeometrySectionNode : PcgPreviewNode
	{
		[Input(Backing = PcgShowBackingValue.Never, Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Use a connected Sweep profile instead of Outline.")]
		public SweepProfile Source;

		[PcgMemberInfo("Enter points in tracing order. Omit the closing point.")]
		public List<Vector2> Outline = new() { new(-0.5f, -0.5f), new(0.5f, -0.5f), new(0.5f, 0.5f), new(-0.5f, 0.5f) };

		[PcgMemberInfo("Connect the last point of Outline to the first.")]
		public bool Closed = true;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Scale the section before rotation. Negative values reflect it.")]
		public Vector2 Scale = Vector2.one;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Rotate in degrees around the origin of the section.")]
		public float Rotation;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Translate the section after rotation.")]
		public Vector2 Offset;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Cut this distance from each incident edge at each corner. Zero keeps the corner.")]
		public float CornerCut;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Use one segment for a chamfer. Use more segments for a curved corner.")]
		public int CornerSteps = 1;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Set the Z coordinate of this section in the loft.")]
		public float Station;

		[Output]
		[PcgMemberInfo("Transformed 2D profile for Sweep, Extrude or Revolve.")]
		public SweepProfile Profile => default;

		[Output]
		[PcgMemberInfo("Transformed section at the specified station.")]
		public GeometrySection Section => default;
	}
}

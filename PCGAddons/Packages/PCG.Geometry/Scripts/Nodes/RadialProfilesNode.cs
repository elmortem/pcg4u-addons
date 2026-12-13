using System;
using System.Collections.Generic;
using PCG.GraphModel;
using UnityEngine;

namespace PCG.Geometry
{
	[Serializable]
	[PcgNodeInfo("Grow tapered strips and tubes on curved paths from a disk.",
		DisplayName = "Radial Profiles", Category = "Geometry", Tags = new[] { "geometry", "strip", "tuft", "foliage", "radial", "tube" })]
	public sealed class RadialProfilesNode : PcgPreviewNode
	{
		[Input(Connection = PcgConnectionType.Override)]
		public int Seed = 1;

		[Input(Connection = PcgConnectionType.Override)]
		public int Count = 1;

		[Input(Connection = PcgConnectionType.Override)]
		public Vector3 Center;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Radius of the disk of start points, in meters.")]
		public float Radius;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Height of the unbent path.")]
		public float Height = 1;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Horizontal tip offset from the start.")]
		public float Spread;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Vertical distance to subtract at the tip. Uses a quadratic arc.")]
		public float Droop;

		[Input(Connection = PcgConnectionType.Override)]
		[Range(0, .95f)]
		[PcgMemberInfo("Relative variation of height, width and spread per path.")]
		public float Variation;

		[Input(Connection = PcgConnectionType.Override)]
		public float Scale = 1;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Segments of the same path. From and To use fractions of its length. Use Sides 0 for a strip or 3 and above for a tube. Variants chooses among consecutive surface numbers.")]
		public List<RadialBand> Bands = new()
		{
			new RadialBand { To = 1, Width = .1f, TipWidth = .02f, Steps = 3 }
		};

		[Output]
		public GeometryMesh Geometry => default;
	}
}

using System;
using System.Collections.Generic;
using PCG.GraphModel;
using UnityEngine.Splines;
using PCG.Splines;

namespace PCG.Polygons.City
{
	[Serializable]
	[PcgNodeInfo("Builds a unified polygon corridor around open and closed splines.",
		DisplayName = "Spline Corridor Region",
		Category = "Polygons/City",
		Tags = new[] { "spline", "road", "corridor", "region" })]
	public sealed class SplineCorridorRegionNode : PcgPreviewNode
	{
		[Input]
		[PcgMemberInfo("Centerline splines used to build the corridor.", Tags = new[] { "spline", "road", "source" })]
		public PcgSplineSet Splines = new();

		[Input]
		[PcgMemberInfo("Full corridor width in world units when the spline has no width channel.", Tags = new[] { "width", "road" })]
		public float Width = 6f;

		[Input]
		[PcgMemberInfo("Use the pcg.width channel where available.", Tags = new[] { "width", "road" })]
		public bool UseWidthChannel;

		[Input]
		[PcgMemberInfo("Maximum distance between contour samples.", Tags = new[] { "step", "resolution" })]
		public float MaxSegmentLength = 1f;

		[NodeEnum]
		[PcgMemberInfo("Corner join style.", Tags = new[] { "join", "corner" })]
		public RoadJoinType Join = RoadJoinType.Round;

		[NodeEnum]
		[PcgMemberInfo("Open spline end-cap style.", Tags = new[] { "cap", "end" })]
		public RoadCapType Cap = RoadCapType.Round;

		[Output]
		[PcgMemberInfo("Unified corridor regions.", Tags = new[] { "region", "road", "results" })]
		public RegionSet Result => default;
	}
}

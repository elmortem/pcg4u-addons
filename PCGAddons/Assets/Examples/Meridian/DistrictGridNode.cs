using System;
using System.Collections.Generic;
using PCG.GraphModel;
using PCG.Points;
using PCG.Splines;
using UnityEngine;

namespace PCG.Geometry.Examples
{
	[Serializable]
	[PcgNodeInfo("Keep complete blocks inside a closed spline. Route a crossing through the origin if the central square fits.", DisplayName = "District Grid", Category = "Examples/Meridian")]
	public sealed class DistrictGridNode : PcgPreviewNode
	{
		[Input(Backing = PcgShowBackingValue.Never, Connection = PcgConnectionType.Override)]
		public PcgSplineSet Boundary;
		[Input]
		public int Seed = 371;
		[Range(0, 1)]
		public float Traffic = 1;
		public Vector2 Origin;
		public float Pitch = 96;
		public int HubRadius = 1;
		public Vector2 Downtown;
		public float Falloff = 480;
		[PcgMemberInfo("Keep elevated roads and their ramps. Connect Street Network in Whole City mode for all surface streets.")]
		public bool ExpressOnly;
		public List<DistrictRule> Rules = new();
		[Output]
		public PcgPointCloud Results => default;
		[Output]
		public PcgSplineSet Lanes => default;
		[Output]
		public float TrafficScale => default;
	}
}

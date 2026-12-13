using System;
using System.Collections.Generic;
using PCG.GraphModel;
using PCG.Instances;
using PCG.Points;
using UnityEngine;

namespace PCG.Geometry.Examples
{
	[Serializable]
	[PcgNodeInfo("Place crossing markings and signal heads. Use the same Shared Group Maker as the pedestrians and cars.", DisplayName = "Street Crossings", Category = "Examples/Meridian")]
	public sealed class StreetCrossingsNode : PcgPreviewNode
	{
		[Input(Backing = PcgShowBackingValue.Never, Connection = PcgConnectionType.Override)]
		public PcgPointCloud Crossings;
		[PcgMemberInfo("Enable Separate Markings in Street Network to replace its stripes and stop bars. Local X spans the road.")]
		public GameObject CrossingPrefab;
		[PcgMemberInfo("Source road width and zebra depth before fitting to a passage 3.6 m deep.")]
		public Vector2 ReferenceSize = new(16, 3.6f);
		public Vector3 CrossingOffset = new(0, .019f, 0);
		public Vector3 CrossingRotation;
		public Vector3 CrossingScale = Vector3.one;
		[PcgMemberInfo("Two poles per crossing. Local +Z faces oncoming vehicles, +X faces pedestrians. Add Crossing Head to animate lamps.")]
		public GameObject SignalPrefab;
		public Vector3 SignalOffset;
		public Vector3 SignalRotation;
		public Vector3 SignalScale = Vector3.one;
		public CrossingMode Mode = CrossingMode.Timed;
		[PcgMemberInfo("Vehicle green in seconds. In On Demand mode it is the minimum green.")]
		public float VehicleGreen = 23;
		public float Amber = 3;
		public float AllRed = 1.5f;
		public float WalkGreen = 8;
		[PcgMemberInfo("Minimum clearance before vehicle green. The controller waits for the last pedestrian.")]
		public float Clearance = 6;
		[PcgMemberInfo("Distance between crossing centre and the stop bar in metres.")]
		public float StopLine = 3.2f;
		[PcgMemberInfo("Seconds into the initial vehicle phase.")]
		public float Offset;
		[PcgMemberInfo("Maximum additional offset in seconds, chosen from site coordinates.")]
		public float Stagger = 21;

		[Output]
		public PcgPointCloud Markings => default;
		[Output]
		public PcgPointCloud Poles => default;
		[Output]
		public List<InstanceData> Results => default;

		public SignalProgram Program()
		{
			return new SignalProgram
			{
				Mode = Mode,
				Drive = VehicleGreen,
				Amber = Amber,
				AllRed = AllRed,
				Walk = WalkGreen,
				Clear = Clearance,
				StopLine = StopLine
			};
		}
	}
}

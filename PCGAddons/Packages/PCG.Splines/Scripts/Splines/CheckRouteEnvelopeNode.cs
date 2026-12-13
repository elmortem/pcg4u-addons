using System;
using PCG.Attributes;
using PCG.GraphModel;
using PCG.Points;
using UnityEngine;

namespace PCG.Splines
{
	[Serializable]
	[PcgNodeInfo("Check the swept vehicle volume, grade, bend radius and directed access to exits.",
		DisplayName = "Check Route Envelope", Category = "Splines",
		Tags = new[] { "route", "clearance", "vehicle", "validation", "network", "exit" })]
	public sealed class CheckRouteEnvelopeNode : PcgPreviewNode
	{
		[Input(Backing = PcgShowBackingValue.Never)]
		[PcgMemberInfo("Directed routes. Add Int start and end IDs and a Bool isExit flag for network checks.")]
		public PcgSplineSet Routes = new();

		[Input(Backing = PcgShowBackingValue.Never)]
		[PcgMemberInfo("Oriented obstacles. Supply boundsExtents and optional boundsCenter and scale3 columns.")]
		public PcgPointCloud Obstacles = new();

		[Input]
		[PcgMemberInfo("Vehicle width, height and length in graph units. Local +Z follows the route.")]
		public Vector3 Size = new(2, 2, 4);

		[Input]
		[PcgMemberInfo("Position of the box center relative to the path in the vehicle frame.")]
		public Vector3 Pivot = new(0, 1, 0);

		[Input]
		[PcgMemberInfo("Extra clearance on each side, along local X, Y and Z.")]
		public Vector3 Margin;

		[Input]
		[PcgMemberInfo("Maximum arc length between poses in graph units.")]
		public float MaxStep = 1;

		[Input]
		[PcgMemberInfo("Maximum turn between poses, in degrees.")]
		public float MaxTurnDeg = 5;

		[Input]
		[PcgMemberInfo("Spatial tolerance for conservative interval refinement. Unresolved contacts block the route.")]
		public float Precision = 0.01f;

		[Input]
		[PcgMemberInfo("Minimum horizontal bend radius. Zero disables this check.")]
		public float MinRadius;

		[Input]
		[PcgMemberInfo("Maximum absolute rise divided by horizontal run. Zero disables this check.")]
		public float MaxGrade;

		[Input]
		[PcgMemberInfo("Int attribute of the vertex at the start of a directed edge.")]
		public string StartKey = SplineAttributes.StartJunction;

		[Input]
		[PcgMemberInfo("Int attribute of the vertex at the end of a directed edge.")]
		public string EndKey = SplineAttributes.EndJunction;

		[Input]
		[PcgMemberInfo("Start vertex for the directed search.")]
		public int OriginId;

		[Input]
		[PcgMemberInfo("Minimum number of distinct reachable exits. Zero checks individual routes without IDs.")]
		public int RequiredExits;

		[Input]
		[PcgMemberInfo("Maximum 3D separation of endpoints with the same vertex ID.")]
		public float JoinTolerance = 0.01f;

		[Output]
		[PcgMemberInfo("Passable routes with their original attributes.")]
		public PcgSplineSet Clear => default;

		[Output]
		[PcgMemberInfo("Blocked routes with their original attributes.")]
		public PcgSplineSet Blocked => default;

		[Output]
		[PcgMemberInfo("Critical vehicle poses with routeIndex, arc, obstacleIndex, clearance and reason.")]
		public PcgPointCloud Contacts => default;

		[Output]
		[PcgMemberInfo("One record per edge with the critical pose, reason and reachability of the end vertex.")]
		public PcgAttributeSet Reachability => default;

		[Output]
		[PcgMemberInfo("All individual routes pass or the required number of exits is reachable.")]
		public bool Valid => default;
	}
}

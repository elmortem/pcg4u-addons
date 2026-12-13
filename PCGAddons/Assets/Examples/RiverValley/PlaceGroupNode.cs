using System;
using System.Collections.Generic;
using PCG.GraphModel;
using PCG.Instances;
using PCG.Points;

namespace PCG.Geometry.Examples
{
	[Serializable]
	[PcgNodeInfo("Place a shared mesh at scatter sites matching the model attribute.", DisplayName = "Place Scatter Group", Category = "Examples/River Valley")]
	public sealed class PlaceGroupNode : PcgPreviewNode
	{
		public bool Enabled = true;
		public int ModelId;
		public bool SmoothSeams;

		[Input(Backing = PcgShowBackingValue.Never, Connection = PcgConnectionType.Override)]
		public PcgPointCloud Sites;

		[Input(Backing = PcgShowBackingValue.Never, Connection = PcgConnectionType.Override)]
		public IReadOnlyList<InstanceData> Model;

		[Input(Backing = PcgShowBackingValue.Never, Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Optional lower-detail model with the same local scale and pivot.")]
		public IReadOnlyList<InstanceData> Distance;
		[UnityEngine.Range(.005f, .5f)]
		public float RelativeHeight = .045f;

		[Input(Backing = PcgShowBackingValue.Never, Connection = PcgConnectionType.Override)]
		public global::PCG.Splines.PcgSplineSet Lanes;
		public float TravelSpeed;
		public float Stride;
		[PcgMemberInfo("Scale of a 1.8 m figure rigged with eight UV bands. Set zero for simple stride motion.")]
		public float BodyScale;
		[PcgMemberInfo("Join the shared traffic simulation. Use a height between road and pavement. Zero keeps the fixed timetable.")]
		public float CurbHeight;
		[PcgMemberInfo("Center of the right front wheel in local coordinates. Use symmetric axles with the tyre on the ground.")]
		public UnityEngine.Vector3 WheelPivot;
		public UnityEngine.Material WheelRim;
		public UnityEngine.Material WheelTyre;

		[Output]
		public List<InstanceData> Results => default;
	}
}

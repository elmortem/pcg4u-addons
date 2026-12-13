using System;
using PCG.GraphModel;
using UnityEngine;

namespace PCG.Terrain
{
	[Serializable]
	[PcgNodeInfo("Shape a terrain corridor along a spline.",
		DisplayName = "Flatten Along Spline", Category = "Terrain", Tags = new[] { "terrain", "flatten", "layer" })]
	public sealed class FlattenAlongSplineNode : TerrainGradingNode
	{
		public FlattenAlongSplineNode()
		{
			SideSlope = 0.5f;
		}

		[Input(Backing = PcgShowBackingValue.Never)]
		[PcgMemberInfo("Apply the patch along each spline in world coordinates.")]
		public global::PCG.Splines.PcgSplineSet Splines;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Full width in meters when the spline has no width channel.")]
		public float Width = 6;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Use the pcg.width channel where available.")]
		public bool UseWidthChannel = true;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Samples per curve, including the endpoints.")]
		public int Segments = 32;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Smooth the road height within this distance in meters. Keep open ends fixed. Zero uses the exact spline.")]
		public float Smoothing = 6;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Distance in meters over which the brush fades to zero.")]
		public float Falloff = 2;
		[NodeEnum]
		[PcgMemberInfo("Alpha sets the target. Add applies a relative height. Min cuts and Max fills.")]
		public PcgTerrainHeightMode HeightMode;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Vertical offset in meters. Add mode applies this value as a delta.")]
		public float HeightOffset;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Layer strength from zero to one.")]
		public float Opacity = 1;

		[PcgMemberInfo("Cross section in meters. The domain runs from -1 on the right to 1 on the left.")]
		public AnimationCurve Profile = AnimationCurve.Linear(-1, 0, 1, 0);
	}
}

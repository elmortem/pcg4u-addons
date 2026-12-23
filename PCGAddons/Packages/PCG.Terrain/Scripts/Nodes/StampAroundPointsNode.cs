using System;
using PCG.GraphModel;
using PCG.Points;
using UnityEngine;

namespace PCG.Terrain
{
	[Serializable]
	[PcgNodeInfo("Stamp a radial height profile at each point. Use it for craters, rims, mounds and pits.",
		DisplayName = "Stamp Around Points", Category = "Terrain", Tags = new[] { "terrain", "crater", "stamp", "profile", "layer" })]
	public sealed class StampAroundPointsNode : TerrainLayerNode
	{
		[Input(Backing = PcgShowBackingValue.Never)]
		[PcgMemberInfo("Use each point as a stamp center. Point scale multiplies Radius.")]
		public PcgPointCloud Points;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Use this world position when Points is not connected.")]
		public Vector3 Center;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Distance in meters from the center to profile position 1.")]
		public float Radius = 50;

		[PcgMemberInfo("Height from the center outwards. Position 0 is the center and 1 is Radius. The last key ends the stamp.")]
		public AnimationCurve Profile = new(new Keyframe(0, -1), new Keyframe(0.55f, -0.8f), new Keyframe(1, 0.3f), new Keyframe(1.6f, 0));

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Meters for profile value 1.")]
		public float Height = 10;

		[PcgMemberInfo("Multiply Height by point scale.")]
		public bool ScaleHeight = true;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Relative change of the radius around the stamp from zero to one.")]
		public float Irregularity = 0.12f;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Number of irregular bends around the stamp.")]
		public float Lobes = 5;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Seed for the irregular outline.")]
		public int Seed = 1;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Outer part of the stamp that blends into the terrain, from zero to one.")]
		public float Blend = 0.3f;

		[NodeEnum]
		[PcgMemberInfo("Add changes the surface by the profile. Alpha, Min and Max place the profile at the point height.")]
		public PcgTerrainHeightMode HeightMode = PcgTerrainHeightMode.Add;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Vertical offset in meters.")]
		public float HeightOffset;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Layer strength from zero to one.")]
		public float Opacity = 1;
	}
}

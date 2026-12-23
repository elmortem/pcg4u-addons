using System;
using PCG.GraphModel;
using UnityEngine;

namespace PCG.Terrain
{
	[Serializable]
	[PcgNodeInfo("Shape terrain with any noise. Add hills, ridges, warped rock or terraces.",
		DisplayName = "Heights By Noise", Category = "Terrain", Tags = new[] { "terrain", "noise", "heights", "terraces", "layer" })]
	public sealed class HeightsByNoiseNode : TerrainFieldNode
	{
		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Height difference in meters between noise values zero and one.")]
		public float Amplitude = 20;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Noise value that leaves the height unchanged. Use 0.5 to raise and cut. Use 0 to raise only.")]
		public float Middle = 0.5f;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Step height in meters. Zero disables terraces.")]
		public float TerraceHeight;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Zero keeps the slope smooth. One makes vertical steps.")]
		public float TerraceSharpness = 0.7f;

		[NodeEnum]
		[PcgMemberInfo("Add changes the surface by the noise height. Alpha, Min and Max use Height Offset plus noise as a world height.")]
		public PcgTerrainHeightMode HeightMode = PcgTerrainHeightMode.Add;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Vertical offset in meters.")]
		public float HeightOffset;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Layer strength from zero to one.")]
		public float Opacity = 1;
	}
}

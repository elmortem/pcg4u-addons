using System;
using PCG.GraphModel;
using UnityEngine;

namespace PCG.Terrain
{
	[Serializable]
	[PcgNodeInfo("Paint a terrain layer by height and slope with a noisy edge or in patches.",
		DisplayName = "Splat By Height", Category = "Terrain", Tags = new[] { "terrain", "splat", "height", "noise", "snow", "layer" })]
	public sealed class SplatByHeightNode : TerrainFieldNode
	{
		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Move the height interval up and down by up to this distance in meters. Requires Noise.")]
		public float HeightShift;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Noise values above one minus Coverage receive paint. One covers the full area.")]
		public float Coverage = 1;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Soft edge of the patches in noise units.")]
		public float PatchFeather = 0.1f;

		[NodeEnum]
		[PcgMemberInfo("Blend a target channel, increase its weight or keep the larger weight.")]
		public PcgTerrainSplatMode SplatMode;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Select a saved terrain layer. The composite can add it to its channel list.")]
		public TerrainLayer Paint;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Layer strength from zero to one.")]
		public float Opacity = 1;
	}
}

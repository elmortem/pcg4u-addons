using System;
using PCG.GraphModel;
using UnityEngine;

namespace PCG.Terrain
{
	[Serializable]
	[PcgNodeInfo("Route rain down a terrain and carve active and abandoned river channels. Connect each output to Layers on one Terrain Stack Source.",
		DisplayName = "Watershed Erosion", Category = "Terrain", Tags = new[] { "river", "rain", "erosion", "rock", "gully" })]
	public sealed class WatershedNode : TerrainLayerNode
	{
		[Input(Backing = PcgShowBackingValue.Never, MultipleEdges = true)]
		[PcgMemberInfo("Active centerlines in world space. Water flows toward the lower end. At equal heights, draw downstream.")]
		public global::PCG.Splines.PcgSplineSet Rivers;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Maximum gap in meters from a tributary outlet to the receiving bank. Use zero to keep the original paths.")]
		public float JoinDistance = 4;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Maximum difference in water level in meters at a possible junction.")]
		public float JoinHeight = 3;

		[Input(Backing = PcgShowBackingValue.Never, MultipleEdges = true)]
		[PcgMemberInfo("Former courses. Use world Y at the former water level. Use separate curves for cutoffs.")]
		public global::PCG.Splines.PcgSplineSet FormerChannels;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Full active channel width in meters. A pcg.width spline channel overrides this value.")]
		public float Width = 12;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Depth below spline Y in meters.")]
		public float Depth = 2.2f;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Bank transition distance in meters. Deep cuts use a wider transition to reduce cliffs.")]
		public float BankWidth = 10;

		[Range(0, 1)]
		[PcgMemberInfo("Shift the deep channel to the outer bank. Build gravel bars on the inner bank.")]
		public float BendBias = .8f;

		[Range(0, 1)]
		[PcgMemberInfo("Fraction of former depth filled with sediment. Raise the old spline to drain its pool.")]
		public float Infill = .8f;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Maximum rain incision in meters. Zero disables runoff.")]
		public float RainCut = 1.2f;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Contributing slope area in square meters at which a water track starts to cut deeply.")]
		public float Catchment = 60;

		[Range(0, 1)]
		[PcgMemberInfo("Fraction of removed soil available for redeposition downhill.")]
		public float Sediment = .65f;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Optional readable linear height map. Dark rock erodes first. White ridges resist erosion.")]
		public Texture2D RockHeight;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("World size of one texture tile in meters.")]
		public float RockScale = 14;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Maximum direct loss of soft rock on slopes in meters.")]
		public float RockCut = .65f;

		[PcgMemberInfo("Optional saved layer for gravel bars and old channels.")]
		public TerrainLayer Gravel;

		[PcgMemberInfo("Optional saved layer for exposed rock on steep ground.")]
		public TerrainLayer Stone;

		[PcgMemberInfo("Optional saved layer for wet banks, gullies and sediment fans.")]
		public TerrainLayer Silt;

		[Output]
		[PcgMemberInfo("Resolved active centerlines in world space, with water levels and full pcg.width values. Connect these to other terrain tools.")]
		public global::PCG.Splines.PcgSplineSet Channels => default;

		[Output]
		public PcgTerrainPatch GravelLayer => default;

		[Output]
		public PcgTerrainPatch StoneLayer => default;

		[Output]
		public PcgTerrainPatch SiltLayer => default;
	}
}

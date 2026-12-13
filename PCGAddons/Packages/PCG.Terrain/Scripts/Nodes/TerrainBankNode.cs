using System;
using PCG.GraphModel;
using PCG.Splines;

namespace PCG.Terrain
{
	[Serializable]
	public abstract class TerrainBankNode : TerrainLayerNode
	{
		[Input(Backing = PcgShowBackingValue.Never, MultipleEdges = true)]
		[PcgMemberInfo("Connect Watershed Channels. Keep the wet bed intact and fade the layer across the bank.")]
		public PcgSplineSet Channels;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Full water width in meters for splines without pcg.width.")]
		public float ChannelWidth = 12;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Fade distance from the water edge in meters.")]
		public float BankBlend = 8;
	}
}

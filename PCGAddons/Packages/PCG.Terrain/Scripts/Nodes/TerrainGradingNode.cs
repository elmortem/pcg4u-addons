using System;
using PCG.GraphModel;

namespace PCG.Terrain
{
	[Serializable]
	public abstract class TerrainGradingNode : TerrainBankNode
	{
		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Target rise per horizontal meter for cut and fill. Set to zero to use only Falloff.")]
		public float SideSlope;

		[Input(Connection = PcgConnectionType.Override)]
		[PcgMemberInfo("Maximum width in meters for adaptive shoulders. A zero Falloff keeps a sharp edge.")]
		public float ShoulderLimit = 48;
	}
}

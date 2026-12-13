using PCG.Points;

namespace PCG.Terrain
{
	internal struct BiomeProposal
	{
		public PointData Point;
		public int Rule;
		public int Group;
		public float Slope;
		public float Exposure;
		public float Moisture;
		public float WaterHeight;
		public uint Key;
	}
}

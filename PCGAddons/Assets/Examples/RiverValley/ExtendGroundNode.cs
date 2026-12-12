using System;
using PCG.GraphModel;

namespace PCG.Geometry.Examples
{
	[Serializable]
	[PcgNodeInfo("Continue a square height grid out to a rough horizon with shared edge vertices.", DisplayName = "Extend Ground", Category = "Examples/River Valley")]
	public sealed class ExtendGroundNode : PcgPreviewNode
	{
		[Input(Backing = PcgShowBackingValue.Never, Connection = PcgConnectionType.Override)]
		public GeometryMesh Grid;
		public int Rings = 64;
		public float Distance = 850f;
		public float Relief = 85f;
		public float Frequency = .008f;
		public int Surface = 37;
		public int Seed = 211;
		[Output]
		public GeometryMesh Geometry => default;
	}
}

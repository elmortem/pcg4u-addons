using System;

namespace PCG.Geometry
{
	[Serializable]
	public struct GeometryAtlasSlot
	{
		public int Source;
		public int Target;
		public int Tile;
		public bool Fit;
	}
}

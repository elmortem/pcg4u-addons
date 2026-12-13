using System;

namespace PCG.Geometry
{
	[Serializable]
	public struct RadialBand
	{
		public float From;
		public float To;
		public float Width;
		public float TipWidth;
		public float Bulge;
		public int Steps;
		public int Sides;
		public bool Caps;
		public int Surface;
		public int Variants;
	}
}

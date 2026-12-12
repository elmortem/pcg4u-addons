using System;
using UnityEngine;

namespace PCG.Geometry
{
	[Serializable]
	public struct HeightBand
	{
		public Vector2 Center;
		public Vector2 Size;
		public float Rotation;
		public float Feather;
		public float Roundness;
		public float Height;
		public Vector2 Slope;
		public float Amplitude;
		public float Wavelength;
		public float Warp;
		public float WarpLength;
		public bool Relative;
		public int Surface;
	}
}
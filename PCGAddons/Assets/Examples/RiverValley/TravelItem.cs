using System;
using UnityEngine;

namespace PCG.Geometry.Examples
{
	[Serializable]
	public struct TravelItem
	{
		public Transform Target;
		public MeshFilter Filter;
		public int Path;
		public float Start;
		public float Period;
	}
}

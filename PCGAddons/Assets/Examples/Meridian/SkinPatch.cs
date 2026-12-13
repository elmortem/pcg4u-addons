using System;
using UnityEngine;

namespace PCG.Geometry.Examples
{
	[Serializable]
	public struct SkinPatch
	{
		public int Columns;
		public Vector3[] Points;
		public int Surface;
		public bool Reverse;
		public int USteps;
		public int VSteps;
	}
}

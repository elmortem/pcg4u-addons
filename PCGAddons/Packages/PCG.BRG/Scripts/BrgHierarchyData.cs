using System;
using UnityEngine;

namespace PCG.BRG
{
	[Serializable]
	public sealed class BrgHierarchyData : BrgInstanceData
	{
		public const string ColorColumn = "brgColor";
		public global::BRG.BrgPart[] Parts = Array.Empty<global::BRG.BrgPart>();
		public float CellSize = 64;
		public int MaxItems = 1024;
		public Matrix4x4 LodLocalMatrix = Matrix4x4.identity;
		public Vector3 LodCenter;
		public float LodSize;
	}
}

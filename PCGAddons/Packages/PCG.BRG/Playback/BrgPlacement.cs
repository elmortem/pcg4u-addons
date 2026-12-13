using System;
using UnityEngine;

namespace BRG
{
	[Serializable]
	public struct BrgPlacement
	{
		public Matrix4x4 Matrix;
		public Vector4 Color;
		public Vector3 Center;
		public float Height;
		public Bounds Bounds;
	}
}

using System;
using UnityEngine;

namespace PCG.Geometry
{
	[Serializable]
	public struct ShapeGrid
	{
		public SolidShape Shape;
		public Vector3 Center;
		public Vector3 Size;
		public Vector3 Rotation;
		public int Surface;
		public int Columns;
		public Vector3 ColumnStep;
		public int Rows;
		public Vector3 RowStep;
		[Range(0, 0.95f)]
		public float Variation;
	}
}

using System;
using UnityEngine;

namespace PCG.Geometry
{
	[Serializable]
	public struct SurfaceScatterRule
	{
		public int Id;
		public int Attempts;
		[Tooltip("Required surface number on the top triangle. Use -1 to accept all surfaces.")]
		public int Surface;
		[Tooltip("Center of the sampling rectangle. Y offsets the surface or sets the absolute height.")]
		public Vector3 Center;
		public Vector2 Size;
		[Tooltip("Uniform scale range. Leave both values at zero for unit scale.")]
		public Vector2 ScaleRange;
		public Vector2 YawRange;
		[Tooltip("Accepted surface heights, inclusive. Leave both values at zero to disable.")]
		public Vector2 HeightRange;
		[Range(0, 1)]
		public float MinUp;
		[Tooltip("Exclusion radius in meters. Zero opts out of spacing checks.")]
		public float Spacing;
		public bool Absolute;
	}
}

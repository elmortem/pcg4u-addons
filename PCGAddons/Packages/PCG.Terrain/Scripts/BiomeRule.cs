using System;
using UnityEngine;

namespace PCG.Terrain
{
	[Serializable]
	public struct BiomeRule
	{
		[Tooltip("Integer model attribute for placement.")]
		public int ModelId;

		[Tooltip("World Y in metres. Set both ends to zero to accept any height.")]
		public Vector2 Height;

		[Tooltip("Slope in degrees from zero to 90. Set both ends to zero to disable.")]
		public Vector2 Slope;

		[Tooltip("Moisture from zero (dry) to one (wet). Set both ends to zero to disable.")]
		public Vector2 Moisture;

		[Tooltip("Exposure from -1 (away) to 1 (toward the light). Set both ends to zero to disable.")]
		public Vector2 Exposure;

		[Tooltip("Optional paint mask. Multiply the weight by the terrain layer sample.")]
		public TerrainLayer Layer;

		[Tooltip("Relative likelihood. Zero disables the rule.")]
		public float Weight;

		[Range(0, 1)]
		[Tooltip("Concentrate this model in coherent groups. Zero scatters it uniformly.")]
		public float Grouping;

		[Tooltip("Range of scale multipliers. Leave both ends at zero for unit scale.")]
		public Vector2 Scale;

		[Tooltip("Vertical offset of the root in metres. Negative values bury the base.")]
		public float RootOffset;

		[Tooltip("Horizontal exclusion radius in metres. Adjacent radii add together. Spacing still applies.")]
		public float Radius;

		[Tooltip("Maximum accepted points for this rule. Zero removes the limit.")]
		public int MaxCount;

		[Tooltip("Face downhill instead of using a random yaw. Flat ground uses the candidate angle.")]
		public bool AlignToSlope;

		[Tooltip("Additional clockwise yaw in degrees.")]
		public float YawOffset;

		[Tooltip("Use the sampled terrain normal instead of the world up vector on output points.")]
		public bool UseSurfaceNormal;
	}
}

using System;
using UnityEngine;

namespace PCG.Geometry.Examples
{
	[Serializable]
	public struct DistrictRule
	{
		public DistrictZone Zone;
		public int[] Models;
		public int[] OuterModels;
		public Vector3 Offset;
		public float Yaw;
		public int Copies;
		public int Repeats;
		public Vector3 Step;
		public float Slope;
		public bool Traffic;
		public float Corner;
		public Vector3[] Path;
		public bool Straight;
		public bool UseApproaches;
		public bool SkipAtExit;
		public bool Local;
		public float Landing;
		public bool QuarterTurn;
		public Vector2 Jitter;
		public Vector2 SizeRange;
		public Vector2 HeightRange;
		public float EdgeHeight;
		public float Probability;
	}
}

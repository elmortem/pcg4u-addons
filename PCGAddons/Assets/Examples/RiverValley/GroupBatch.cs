using PCG.Instances;
using UnityEngine;

namespace PCG.Geometry.Examples
{
	public sealed class GroupBatch : InstanceData
	{
		public MeshInstanceData[] Parts;
		public MeshInstanceData[] DistantParts;
		public float RelativeHeight;
		public Matrix4x4[] Placements;
		public bool SmoothSeams;
		public TravelPath[] Paths;
		public TravelItem[] Travel;
		public float Speed;
		public float Stride;
		public float BodyScale;
		public float CurbHeight;
		public Vector3 WheelPivot;
		public Material WheelRim;
		public Material WheelTyre;
	}
}

using PCG.Instances;
using UnityEngine;

namespace PCG.Geometry.Examples
{
	public sealed class GroupBatch : InstanceData
	{
		public MeshInstanceData[] Parts;
		public Matrix4x4[] Placements;
		public bool SmoothSeams;
	}
}

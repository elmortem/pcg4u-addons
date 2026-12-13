using PCG.Instances;
using UnityEngine;

namespace PCG.Geometry.Examples
{
	public sealed class CrossingBatch : InstanceData
	{
		public SignalProgram Program;
		public CrossingSite[] Crossings;
		public GameObject Markings;
		public GameObject Signal;
		public Matrix4x4[] MarkingTransforms;
		public Matrix4x4[] PoleTransforms;
	}
}

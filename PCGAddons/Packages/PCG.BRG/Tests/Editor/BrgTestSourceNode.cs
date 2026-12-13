using System;
using System.Collections.Generic;
using PCG.GraphModel;
using PCG.Instances;
using PCG.Points;
using UnityEngine;

namespace PCG.BRG.Tests
{
	[Serializable]
	[PcgHideInMenu]
	[PcgNodeInfo("BRG test data.", DisplayName = "BRG Test Source", Category = "Testing")]
	public sealed class BrgTestSourceNode : PcgNode
	{
		public GameObject Prefab;
		public int Count;
		public int Offset;

		[Output]
		public PcgPointCloud Points => default;
		[Output]
		public List<BrgInstanceData> Batches => default;
		[Output]
		public List<GameObjectInstanceData> Instances => default;
	}
}

using System;
using System.Collections.Generic;
using PCG.GraphModel;
using PCG.Instances;

namespace PCG.Geometry.Examples
{
	[Serializable]
	[PcgNodeInfo("Prepare Place Scatter Group inputs in parallel, then place the changed groups in connection order.", DisplayName = "Batch Scatter Groups", Category = "Examples/River Valley")]
	public sealed class ScatterGroupsNode : PcgNode
	{
		[Input(Backing = PcgShowBackingValue.Never)]
		public IReadOnlyList<InstanceData> Groups;

		[Output]
		public List<InstanceData> Results => default;
	}
}

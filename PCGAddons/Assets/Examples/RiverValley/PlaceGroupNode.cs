using System;
using System.Collections.Generic;
using PCG.GraphModel;
using PCG.Instances;
using PCG.Points;

namespace PCG.Geometry.Examples
{
	[Serializable]
	[PcgNodeInfo("Place a shared mesh at scatter sites matching the model attribute.", DisplayName = "Place Scatter Group", Category = "Examples/River Valley")]
	public sealed class PlaceGroupNode : PcgPreviewNode
	{
		public bool Enabled = true;
		public int ModelId;
		public bool SmoothSeams;

		[Input(Backing = PcgShowBackingValue.Never, Connection = PcgConnectionType.Override)]
		public PcgPointCloud Sites;

		[Input(Backing = PcgShowBackingValue.Never, Connection = PcgConnectionType.Override)]
		public IReadOnlyList<InstanceData> Model;

		[Output]
		public List<InstanceData> Results => default;
	}
}

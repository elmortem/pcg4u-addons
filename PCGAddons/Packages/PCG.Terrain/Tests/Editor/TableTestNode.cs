using System;
using PCG.Attributes;
using PCG.GraphModel;

namespace PCG.Terrain.Tests
{
	[Serializable]
	public sealed class TableTestNode : PcgNode
	{
		[Output]
		public PcgAttributeSet Table => default;
	}
}

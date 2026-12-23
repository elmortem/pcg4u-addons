using PCG.Attributes;
using PCG.Exec;

namespace PCG.Terrain.Tests
{
	public sealed class TableTestNodeExecutor : PcgSyncNodeExecutor<TableTestNode>
	{
		public PcgOutput<PcgAttributeSet> Table;

		protected override void DoCompute()
		{
		}
	}
}

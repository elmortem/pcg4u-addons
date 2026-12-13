using PCG.Exec;

namespace PCG.Octree
{
	public sealed class PcgOctreeUpgraderV2 : PcgGraphUpgrader
	{
		public override string Library => "com.elmortem.pcg.octree";
		public override int TargetVersion => 2;

		public override void Upgrade(PcgGraphUpgradeContext context)
		{
			foreach (var node in context.Data.Nodes)
			{
				if (node is PointsNearPointsOctreeNode select)
				{
					select.DistanceMode = PcgOctreeDistanceMode.LegacyDiameter;
					select.Coincident = PcgOctreeCoincident.IgnoreEqualPosition;
				}
			}
		}
	}
}

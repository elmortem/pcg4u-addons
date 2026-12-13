using PCG.Exec;

namespace PCG.Splines
{
	public sealed class PcgSplinesUpgraderV2 : PcgGraphUpgrader
	{
		public override string Library => "com.elmortem.pcg.splines";
		public override int TargetVersion => 2;

		public override void Upgrade(PcgGraphUpgradeContext context)
		{
			foreach (var node in context.Data.Nodes)
			{
				if (node is SplineWidthNode width)
				{
					width.Mode = SplineWidthMode.Constant;
				}
			}
		}
	}
}

using PCG.Exec;

namespace PCG.Mazes
{
	public sealed class PcgMazesUpgraderV2 : PcgGraphUpgrader
	{
		public override string Library => "com.elmortem.pcg.mazes";
		public override int TargetVersion => 2;

		public override void Upgrade(PcgGraphUpgradeContext context)
		{
			foreach (var node in context.Data.Nodes)
			{
				if (node is MazeMstGraphNode maze)
				{
					maze.Disconnected = MazeDisconnectedMode.FirstWithWarning;
				}
			}
		}
	}
}

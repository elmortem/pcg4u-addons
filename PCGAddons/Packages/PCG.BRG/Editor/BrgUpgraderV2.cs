using PCG.Exec;

namespace PCG.BRG
{
	public sealed class BrgUpgraderV2 : PcgGraphUpgrader
	{
		public override string Library => "com.elmortem.pcg.brg";
		public override int TargetVersion => 2;

		public override void Upgrade(PcgGraphUpgradeContext context)
		{
			foreach (var node in context.NodesOf<GameObjectToBrgNode>())
			{
				node.Prototype = BrgPrototypeMode.SingleMesh;
				node.ShadowMode = BrgShadowMode.UseRenderer;
				node.ColorSelector = "";
				node.CellSize = 64;
				node.MaxItems = 1024;
				context.Log($"Game Object To BRG {node.NodeId} retains Single Mesh and white instance color.");
			}
		}
	}
}

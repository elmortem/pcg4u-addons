using PCG.Exec;

namespace PCG.Terrain
{
	public sealed class TerrainUpgraderV2 : PcgGraphUpgrader
	{
		public override string Library => "com.elmortem.pcg.terrain";
		public override int TargetVersion => 2;

		public override void Upgrade(PcgGraphUpgradeContext context)
		{
			foreach (var output in context.NodesOf<TerrainTilesOutputNode>())
			{
				bool linked = context.EdgesOutOf(output.NodeId).Exists(edge =>
					edge.FromPort == nameof(TerrainTilesOutputNode.ApplyOnGenerate) &&
					context.FindNode(edge.ToNodeId) is ResultNode);
				string mode = linked ? "Apply On Generate" : "manual Apply Tiles";
				context.Log($"Terrain Tiles Output {output.NodeId} retained {mode} and its existing output assignments.");
			}
		}
	}
}

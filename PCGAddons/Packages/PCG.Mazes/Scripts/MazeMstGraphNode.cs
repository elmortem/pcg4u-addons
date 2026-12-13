using PCG.GraphModel;
using PCG.Mazes.Graphs;
using PCG.Points;

namespace PCG.Mazes
{
	[System.Serializable]
	[PcgNodeInfo("Carves a maze from a graph via a minimum spanning tree.",
		DisplayName = "Maze MST Graph",
		Category = "Mazes",
		Tags = new[] { "graph", "maze", "mst" })]
	public class MazeMstGraphNode : PcgPreviewNode
	{
		[Input]
		[PcgMemberInfo("Source graph to carve the maze from.", Tags = new[] { "graph", "source" })]
		public Graph Graph;

		[Input]
		[PcgMemberInfo("Deterministic seed. Zero uses 0x9E3779B9. Negative values use their 32-bit bit pattern.", Tags = new[] { "seed", "random" })]
		public int Seed = 0;

		[NodeEnum]
		[PcgMemberInfo("Reject a disconnected graph, keep all components or keep only the first with a warning.")]
		public MazeDisconnectedMode Disconnected = MazeDisconnectedMode.Error;

		[Output]
		[PcgMemberInfo("The carved maze graph.", Tags = new[] { "graph", "results" })]
		public Graph Result => default;

		[Output]
		[PcgMemberInfo("Points at the maze dead ends.", Tags = new[] { "points", "ends" })]
		public PcgPointCloud EndPoints => default;
	}
}

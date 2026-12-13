using System.Threading;
using Cysharp.Threading.Tasks;
using PCG.Exec;
using PCG.GraphModel;
using PCG.Mazes.Graphs;
using PCG.Mazes.Utilities;
using PCG.Points;
using PCG.Utilities;
using UnityEngine;

namespace PCG.Mazes
{
	public class MazeMstGraphNodeExecutor : PcgAsyncPreviewNodeExecutor<MazeMstGraphNode>, INodeInfo, IPointsCount
	{
		public PcgOutput<Graph> Result;
		public PcgOutput<PcgPointCloud> EndPoints;

		private Graph _skipped;
		public override bool CanCache => false;
		public override bool IsEmpty => Result.Value == null || EndPoints.Value == null;
		public bool HasNodeInfo => !IsEmpty;
		public string NodeInfo { get; private set; }
		public int PointsCount => EndPoints.TotalPointCount();

		protected override async UniTask DoComputeAsync(CancellationToken ct)
		{
			var input = GetInputValue(nameof(Data.Graph), Data.Graph) ?? new Graph();
			int seed = GetInputValue(nameof(Data.Seed), Data.Seed);
			string address = Address.ToKey();
			var mode = Data.Disconnected;
			MazeForest forest = null;
			using var ends = EndPoints.RentLease(0);
			await PcgWorkerScheduler.RunWithProgressAsync(this, () =>
			{
				forest = new MazeForest(input, seed, mode, address, ct);
			}, ct);
			await PcgWorkerScheduler.RunIndexedWithProgressAsync(this, forest.TreeCount, forest.Build, ct);
			await PcgWorkerScheduler.RunWithProgressAsync(this, () => forest.Merge(ends.Value), ct);
			ct.ThrowIfCancellationRequested();

			NodeInfo = $"{forest.TreeCount} trees, {ends.Value.Count} dead ends";
			if (forest.Omitted > 0)
			{
				NodeInfo += $"\nWarning: {forest.Omitted} disconnected components omitted";
			}
			_skipped = forest.Skipped;
			Result.Value = forest.Result;
			ends.Publish();
		}

		public override void DrawPreview(Transform transform)
		{
			if (IsEmpty)
			{
				return;
			}

			var options = GetGizmosOptions();
			var matrix = Gizmos.matrix;
			var color = Gizmos.color;
			try
			{
				Gizmos.matrix = transform.localToWorldMatrix;
				Gizmos.color = new Color(1f, 0.45f, 0.1f, 0.7f);
				GraphGizmoUtility.DrawGraph(_skipped);
				DrawSingles(_skipped);
				Gizmos.color = Color.cyan;
				GraphGizmoUtility.DrawGraph(Result.Value);
				DrawSingles(Result.Value);
			}
			finally
			{
				Gizmos.color = color;
				Gizmos.matrix = matrix;
			}
			GizmosUtility.DrawPoints(this, EndPoints.Value, options, transform);
		}

		private static void DrawSingles(Graph graph)
		{
			foreach (var vertex in graph.Nodes)
			{
				if (vertex.Edges.Count == 0)
				{
					Gizmos.DrawWireSphere(new Vector3(vertex.Point.x, 0, vertex.Point.y), 0.1f);
				}
			}
		}
	}
}

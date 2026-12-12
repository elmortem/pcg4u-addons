using System.Threading;
using Cysharp.Threading.Tasks;
using PCG.Exec;
using PCG.GraphModel;
using PCG.Points;
using PCG.Utilities;
using UnityEngine;

namespace PCG.Grammar.Editors
{
	public sealed class RegionEdgesToSegmentsNodeExecutor : PcgAsyncPreviewNodeExecutor<RegionEdgesToSegmentsNode>, IPointsCount, IShowResults, INodeInfo
	{
		public PcgOutput<PcgPointCloud> Results;
		public PcgOutput<PcgPointCloud> Corners;
		public PcgOutput<PcgPointCloud> Incomplete;

		public override bool IsEmpty => Results.Value == null || Corners.Value == null || Incomplete.Value == null;
		public bool ShowResults { get; set; } = true;
		public int PointsCount => (ShowResults ? Results.Value : Incomplete.Value)?.Count ?? 0;
		public bool HasNodeInfo => !IsEmpty;
		public string NodeInfo => $"Edges {Results.Value.Count} · Corners {Corners.Value.Count} · Incomplete {Incomplete.Value.Count}";

		protected override async UniTask DoComputeAsync(CancellationToken ct)
		{
			var inputs = GrammarRegion.Collect(GetInputValues(nameof(Data.Regions), Data.Regions), ct);
			float offset = GetInputValue(nameof(Data.Offset), Data.Offset);
			float height = GetInputValue(nameof(Data.Height), Data.Height);
			float depth = GetInputValue(nameof(Data.Depth), Data.Depth);
			float clearance = GetInputValue(nameof(Data.CornerClearance), Data.CornerClearance);
			bool miter = GetInputValue(nameof(Data.Miter), Data.Miter);
			bool holes = GetInputValue(nameof(Data.IncludeHoles), Data.IncludeHoles);
			var layouts = new GrammarContourLayout[inputs.Count];
			await PcgWorkerScheduler.RunIndexedWithProgressAsync(this, layouts.Length, i =>
			{
				layouts[i] = new GrammarContourLayout(inputs[i], offset, height, depth, clearance, miter, holes, ct);
			}, ct);
			using var segments = Results.RentLease(0);
			using var corners = Corners.RentLease(0);
			using var missing = Incomplete.RentLease(0);
			await PcgWorkerScheduler.RunWithProgressAsync(this, () =>
			{
				foreach (var layout in layouts)
				{
					ct.ThrowIfCancellationRequested();
					segments.Value.Append(layout.Segments);
					corners.Value.Append(layout.Corners);
					missing.Value.Append(layout.Incomplete);
				}
			}, ct);
			ct.ThrowIfCancellationRequested();
			segments.Publish();
			corners.Publish();
			missing.Publish();
		}

		public override void DrawPreview(Transform transform)
		{
			GizmosUtility.DrawPoints(this, ShowResults ? Results.Value : Incomplete.Value, GetGizmosOptions(), transform);
			if (ShowResults)
			{
				GizmosUtility.DrawPoints(this, Corners.Value, GetGizmosOptions(), transform);
			}
		}
	}
}

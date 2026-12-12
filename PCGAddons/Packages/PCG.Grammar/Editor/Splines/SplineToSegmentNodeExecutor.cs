using System.Threading;
using Cysharp.Threading.Tasks;
using PCG.Exec;
using PCG.GraphModel;
using PCG.Points;
using PCG.Splines;
using PCG.Utilities;
using UnityEngine;

namespace PCG.Grammar.Editors
{
	public sealed class SplineToSegmentNodeExecutor : PcgAsyncPreviewNodeExecutor<SplineToSegmentNode>, IPointsCount
	{
		public PcgOutput<PcgPointCloud> Results;
		public override bool IsEmpty => Results.Value == null;
		public int PointsCount => Results.Value?.Count ?? 0;

		protected override async UniTask DoComputeAsync(CancellationToken ct)
		{
			var sources = await GrammarSplineSource.Capture(this, GetInputValues(nameof(Data.Splines), Data.Splines), ct);
			float height = GetInputValue(nameof(Data.Height), Data.Height);
			float depth = GetInputValue(nameof(Data.Depth), Data.Depth);
			var slots = new PcgPointCloud[sources.Count];
			var widths = new float[sources.Count][];
			using var scope = OperationScope.Start(this);
			for (int i = 0; i < sources.Count; i++)
			{
				var source = sources[i];
				var path = source.Snapshot;
				var spline = source.Set[source.Row];
				if (!spline.TryGetFloatData(SplineWidthUtility.DataKey, out var data) || data == null || data.Count == 0 || path.Length <= 0)
				{
					continue;
				}
				widths[i] = new float[path.CurveCount];
				for (int k = 0; k < path.CurveCount; k++)
				{
					float t = (path.PrefixLengths[k] + path.CurveLengths[k] * 0.5f) / path.Length;
					widths[i][k] = SplineWidthUtility.Evaluate(spline, t, 0);
					if (scope.ShouldYield(ct: ct))
					{
						await scope.YieldAsync(ct);
					}
				}
			}
			await PcgWorkerScheduler.RunIndexedWithProgressAsync(this, slots.Length, index =>
			{
				var input = sources[index];
				slots[index] = GrammarSplineFrame.Segments(input.Snapshot, input.Set.Attributes, input.Row, index, height, depth, ct, widths[index]);
			}, ct);

			using var lease = Results.RentLease(0);
			await PcgWorkerScheduler.RunWithProgressAsync(this, () =>
			{
				foreach (var slot in slots)
				{
					ct.ThrowIfCancellationRequested();
					lease.Value.Append(slot);
				}
			}, ct);
			ct.ThrowIfCancellationRequested();
			lease.Publish();
		}

		public override void DrawPreview(Transform transform)
		{
			GizmosUtility.DrawPoints(this, Results.Value, GetGizmosOptions(), transform);
		}
	}
}

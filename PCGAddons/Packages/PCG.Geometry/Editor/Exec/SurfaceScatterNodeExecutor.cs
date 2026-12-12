using System.Threading;
using Cysharp.Threading.Tasks;
using PCG.Exec;
using PCG.Points;
using PCG.Utilities;
using UnityEngine;

namespace PCG.Geometry
{
	public sealed class SurfaceScatterNodeExecutor : PcgAsyncPreviewNodeExecutor<SurfaceScatterNode>, IPointsCount
	{
		public PcgOutput<PcgPointCloud> Results;
		public override bool IsEmpty => Results.Value == null;
		public int PointsCount => IsEmpty ? 0 : Results.Value.Count;

		protected override async UniTask DoComputeAsync(CancellationToken ct)
		{
			var source = GetInputValue(nameof(Data.Source), Data.Source);
			int seed = GetInputValue(nameof(Data.Seed), Data.Seed);
			var rules = Data.Rules.ToArray();
			var work = new GeometryWork(ct, () => PcgComputeSystem.ReportProgress(this));
			using var lease = Results.RentLease(0);
			await PcgWorkerScheduler.RunWithProgressAsync(this, () =>
			{
				SurfaceScatter.Build(source, seed, rules, lease.Value, work);
			}, ct);
			ct.ThrowIfCancellationRequested();
			lease.Publish();
		}

		public override void DrawPreview(Transform transform)
		{
			if (!IsEmpty)
			{
				GizmosUtility.DrawPoints(this, Results.Value, GetGizmosOptions(), transform);
			}
		}
	}
}

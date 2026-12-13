using System.Threading;
using Cysharp.Threading.Tasks;
using PCG.Exec;
using PCG.Points;
using PCG.Utilities;
using UnityEngine;

namespace PCG.Geometry.Examples
{
	public sealed class DistrictGridNodeExecutor : PcgAsyncPreviewNodeExecutor<DistrictGridNode>, IPointsCount
	{
		public PcgOutput<PcgPointCloud> Results;
		public PcgOutput<global::PCG.Splines.PcgSplineSet> Lanes;
		public PcgOutput<float> TrafficScale;
		public override bool IsEmpty => Results.Value == null;
		public int PointsCount => IsEmpty ? 0 : Results.Value.Count;

		protected override async UniTask DoComputeAsync(CancellationToken ct)
		{
			var input = GetInputValue(nameof(Data.Boundary), Data.Boundary);
			int seed = GetInputValue(nameof(Data.Seed), Data.Seed);
			var polygon = DistrictGrid.Sample(input);
			var rules = Data.Rules.ToArray();
			for (int i = 0; i < rules.Length; i++)
			{
				if (Data.ExpressOnly && (rules[i].Local || rules[i].Zone is DistrictZone.Block or DistrictZone.Parcel or DistrictZone.Reserve))
				{
					rules[i].Probability = 0;
				}
				if (rules[i].Traffic)
				{
					rules[i].Probability *= Data.Traffic;
				}
			}
			var origin = Data.Origin;
			float pitch = Data.Pitch;
			int radius = Data.HubRadius;
			var center = Data.Downtown;
			float falloff = Data.Falloff;
			var paths = new DistrictPaths(pitch);
			paths.Approaches.SurfaceLinks = Data.ExpressOnly;
			using var lease = Results.RentLease(0);
			await PcgWorkerScheduler.RunWithProgressAsync(this, () =>
			{
				DistrictGrid.Build(polygon, seed, origin, pitch, radius, center, falloff, rules, lease.Value, ct, paths);
			}, ct);
			ct.ThrowIfCancellationRequested();
			Lanes.Value = paths.Finish(lease.Value);
			TrafficScale.Value = Data.Traffic;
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

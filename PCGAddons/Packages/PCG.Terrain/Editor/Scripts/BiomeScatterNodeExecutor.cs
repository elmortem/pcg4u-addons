using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using PCG.Exec;
using PCG.Points;
using PCG.Utilities;
using UnityEngine;

namespace PCG.Terrain
{
	public sealed class BiomeScatterNodeExecutor : PcgAsyncPreviewNodeExecutor<BiomeScatterNode>, IPointsCount
	{
		public PcgOutput<PcgPointCloud> Points;
		public override bool IsEmpty => Points.Value == null;
		public int PointsCount => IsEmpty ? 0 : Points.Value.Count;
		private TerrainData Source => GetInputValue(nameof(Data.Surface), Data.Surface);

		public override int GetVersionSalt()
		{
			if (GetInputPort(nameof(Data.Surface)).Connection?.Owner is TerrainStackSourceNodeExecutor)
			{
				return 0;
			}
			return TerrainInput.Version(Source, null);
		}

		public override void CollectExternalObjects(List<Object> result)
		{
			if (GetInputPort(nameof(Data.Surface)).Connection?.Owner is not TerrainStackSourceNodeExecutor)
			{
				TerrainInput.Collect(Source, null, result);
			}
		}

		protected override async UniTask DoComputeAsync(CancellationToken ct)
		{
			ct.ThrowIfCancellationRequested();
			using var lease = Points.RentLease(0);
			var terrain = Source;
			var candidates = GetInputValue(nameof(Data.Candidates), Data.Candidates);
			if (terrain == null || Data.Rules.Count == 0 || candidates != null && candidates.Count == 0
				|| candidates == null && GetInputPort(nameof(Data.Candidates)).IsConnected)
			{
				lease.Publish();
				return;
			}
			float distance = GetInputValue(nameof(Data.MoistureDistance), Data.MoistureDistance);
			var scatter = new BiomeScatter(terrain, GetInputValue(nameof(Data.Offset), Data.Offset), candidates,
				Data.Rules.ToArray(), GetInputValue(nameof(Data.Seed), Data.Seed), GetInputValue(nameof(Data.Spacing), Data.Spacing),
				GetInputValue(nameof(Data.WaterLevel), Data.WaterLevel), GetInputValue(nameof(Data.MoistureHeight), Data.MoistureHeight),
				distance, GetInputValue(nameof(Data.SunAzimuth), Data.SunAzimuth), GetInputValue(nameof(Data.PatchSize), Data.PatchSize),
				Data.PatchStrength);
			var work = new PcgTerrainWork(ct, () => PcgComputeSystem.ReportProgress(this));
			var water = scatter.Water;
			if (water != null)
			{
				await PcgWorkerScheduler.RunIndexedWithProgressAsync(this, water.Bands, band => water.Rows(band, work), ct);
				await PcgWorkerScheduler.RunIndexedWithProgressAsync(this, water.Bands, band => water.Columns(band, work), ct);
			}
			int remaining = scatter.Bands;
			await PcgWorkerScheduler.RunIndexedWithProgressAsync(this, remaining, band =>
			{
				scatter.Propose(band, work);
				if (Interlocked.Decrement(ref remaining) == 0)
				{
					scatter.Select(lease.Value, work);
				}
			}, ct);
			ct.ThrowIfCancellationRequested();
			lease.Publish();
		}

		public override void DrawPreview(Transform transform)
		{
			if (!IsEmpty)
			{
				GizmosUtility.DrawPoints(this, Points.Value, GetGizmosOptions(), transform);
			}
		}
	}
}

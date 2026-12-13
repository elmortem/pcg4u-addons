using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using PCG.Attributes;
using PCG.Collections;
using PCG.Exec;
using PCG.GraphModel;
using PCG.Points;
using PCG.Splines.Tools;
using PCG.Utilities;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;

namespace PCG.Splines
{
	public sealed class MarkPathIntervalsNodeExecutor : PcgAsyncPreviewNodeExecutor<MarkPathIntervalsNode>, IShowResults, IPointsCount, INodeInfo
	{
		public PcgOutput<PcgPointCloud> Samples;
		public PcgOutput<PcgAttributeSet> Segments;
		public PcgOutput<PcgPointCloud> Markers;

		public float StartTime { get; private set; }
		public float EndTime { get; private set; }
		public float PreviewTime { get; set; }
		public int PointsCount { get; private set; }
		public bool ShowResults { get; set; } = true;
		public override bool CanCache => false;
		public override bool IsEmpty => Segments.Value == null;
		public bool HasNodeInfo => !IsEmpty;
		public string NodeInfo => $"{Samples.Collection?.Count ?? 0} paths, {Segments.Value?.Count ?? 0} segments, {PointsCount} samples";

		protected override async UniTask DoComputeAsync(CancellationToken ct)
		{
			ct.ThrowIfCancellationRequested();
			string address = Address.ToKey();
			string key = GetInputValue(nameof(Data.PathKey), Data.PathKey);
			string name = GetInputValue(nameof(Data.PathName), Data.PathName);
			float step = GetInputValue(nameof(Data.Step), Data.Step);
			float width = GetInputValue(nameof(Data.DefaultWidth), Data.DefaultWidth);
			var progress = new PathProgress(address, GetInputValue(nameof(Data.Progress), Data.Progress),
				GetInputValue(nameof(Data.Delay), Data.Delay), GetInputValue(nameof(Data.Duration), Data.Duration));
			if (!math.isfinite(step) || step <= 0 || !math.isfinite(width) || width <= 0)
			{
				throw new ArgumentException($"{address} Step and Default Width must be finite and positive.");
			}
			var tables = GetInputElements<PcgAttributeSet>(nameof(Data.Intervals));
			if (tables.State != PcgInputState.Unconnected && tables.Count != 1)
			{
				throw new ArgumentException($"{address} Intervals requires one table when connected.");
			}
			var table = tables.State == PcgInputState.Unconnected ? Data.Intervals : (PcgAttributeSet)tables.Elements[0].Data;
			var input = GetInputElements<PcgSplineSet>(nameof(Data.Splines));
			IReadOnlyList<PcgElement> elements = input.State == PcgInputState.Unconnected
				? new[] { PcgElement.Create(Data.Splines) } : input.Elements;

			using var scope = OperationScope.Start(this);
			var paths = new List<PathSampling>();
			for (int i = 0; i < elements.Count; i++)
			{
				var set = (PcgSplineSet)elements[i].Data;
				if (!set.IsValid())
				{
					throw new ArgumentException($"{address} Splines element {i}. Invalid attribute count.");
				}
				for (int row = 0; row < set.Count; row++)
				{
					if (paths.Count > 0 && string.IsNullOrWhiteSpace(key))
					{
						throw new ArgumentException($"{address} Splines element {i}, row {row}. Multiple paths require Path Key.");
					}
					paths.Add(new PathSampling($"{address} Splines element {i}, row {row}.", elements[i], row, paths.Count, key, name));
					await scope.Step(ct: ct);
				}
			}
			await PcgWorkerScheduler.RunWithProgressAsync(this, () => PathInterval.Assign(address, table, paths, ct), ct);
			await PcgWorkerScheduler.RunIndexedWithProgressAsync(this, paths.Count, i => paths[i].Plan(step, ct), ct);
			var leases = new PcgElementLease<PcgPointCloud>[paths.Count];
			var segments = new PcgAttributeSet();
			using var markers = RentElement<PcgPointCloud>(nameof(Markers));
			try
			{
				for (int i = 0; i < paths.Count; i++)
				{
					ct.ThrowIfCancellationRequested();
					await paths[i].Snapshot(scope, progress, width, ct);
					leases[i] = RentElement<PcgPointCloud>(nameof(Samples), paths[i].Source);
				}
				await PcgWorkerScheduler.RunIndexedWithProgressAsync(this, paths.Count, i => paths[i].Fill(leases[i].Value, ct), ct);
				float finish = progress.Delay + progress.Duration;
				await PcgWorkerScheduler.RunWithProgressAsync(this, () =>
				{
					for (int i = 0; i < paths.Count; i++)
					{
						paths[i].Collect(leases[i].Value, segments, markers.Value, finish, ct);
					}
				}, ct);

				ct.ThrowIfCancellationRequested();
				Samples.Release();
				Segments.Release();
				Markers.Release();
				PointsCount = 0;
				foreach (var lease in leases)
				{
					PointsCount += lease.Value.Count;
					lease.Publish();
				}
				Segments.Value = segments;
				markers.Publish();
				StartTime = progress.Delay;
				EndTime = finish;
				PreviewTime = math.clamp(PreviewTime, StartTime, EndTime);
			}
			finally
			{
				foreach (var lease in leases)
				{
					lease?.Dispose();
				}
			}
		}

		public bool IsActive(int row)
		{
			var table = Segments.Value;
			return table.Get<float>("beginTime", row) <= PreviewTime
				&& (PreviewTime < table.Get<float>("endTime", row)
					|| PreviewTime == EndTime && table.Get<float>("end", row) == 1);
		}

		public override void DrawPreview(Transform transform)
		{
			if (IsEmpty || Samples.Collection == null)
			{
				return;
			}
			if (ShowResults)
			{
				GizmosUtility.DrawPoints(Samples.Collection, GetGizmosOptions(), transform);
			}
			else
			{
				GizmosUtility.DrawPoints(this, Markers.Value, GetGizmosOptions(), transform);
			}
			var table = Segments.Value;
			using var scope = new Handles.DrawingScope(Color.cyan, transform.localToWorldMatrix);
			for (int i = 0; i < table.Count; i++)
			{
				if (!IsActive(i))
				{
					continue;
				}
				int path = table.Get<int>(SplineAttributes.SplineIndex, i);
				var cloud = (PcgPointCloud)Samples.Collection.Elements[path].Data;
				int start = table.Get<int>("startIndex", i);
				int end = table.Get<int>("endIndex", i);
				Handles.Label(cloud[start].Position, $"{table.GetManaged<string>("path", i)} / {table.Get<int>("segment", i)}");
				int limit = end == 0 ? cloud.Count : end;
				for (int j = start; j < limit; j++)
				{
					Handles.DrawLine(cloud[j].Position, cloud[(j + 1) % cloud.Count].Position);
				}
			}
		}
	}
}

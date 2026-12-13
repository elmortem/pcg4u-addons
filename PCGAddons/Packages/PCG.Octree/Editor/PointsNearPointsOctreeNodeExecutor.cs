using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using PCG.Collections;
using PCG.Exec;
using PCG.GraphModel;
using PCG.Points;
using PCG.Utilities;
using Unity.Mathematics;
using UnityEngine;

namespace PCG.Octree
{
	public class PointsNearPointsOctreeNodeExecutor : PcgAsyncPreviewNodeExecutor<PointsNearPointsOctreeNode>, IPointsCount, IShowResults
	{
		public PcgOutput<PcgPointCloud> Results;
		public PcgOutput<PcgPointCloud> NearPoints;

		private Bounds _previewBounds;
		private float _previewRadius;
		private bool _previewScale;

		public override bool IsEmpty => Results.Value == null || NearPoints.Value == null;
		public int PointsCount => (ShowResults ? Results : NearPoints).TotalPointCount();
		public bool ShowResults { get; set; } = true;

		protected override async UniTask DoComputeAsync(CancellationToken ct)
		{
			ct.ThrowIfCancellationRequested();
			string address = Address.ToKey();
			bool legacy = Data.DistanceMode == PcgOctreeDistanceMode.LegacyDiameter;
			float radius = GetInputValue(nameof(Data.Radius), Data.Radius) * (legacy ? 2f : 1f);
			if (!math.isfinite(radius) || radius < 0f)
			{
				throw new ArgumentException($"{address}.Radius must be finite and non-negative, including the distance multiplier.");
			}

			float3 center = Data.WorldCenter;
			float size = Data.WorldSize;
			if (!math.all(math.isfinite(center)) || !math.isfinite(size) || size * 0.5f <= 0f)
			{
				throw new ArgumentException($"{address}: WorldCenter must be finite and WorldSize must be finite and positive.");
			}

			bool scale = Data.UseScale;
			bool selfPrune = Data.RemoveThemselves;
			var coincident = Data.Coincident;
			var points = GetInputElements<PcgPointCloud>(nameof(Data.Points));
			var others = GetInputElements<PcgPointCloud>(nameof(Data.OtherPoints));
			var source = WithFallback(points, Data.Points);
			var neighbors = others.State == PcgInputState.Unconnected && points.State == PcgInputState.Unconnected &&
				ReferenceEquals(Data.Points, Data.OtherPoints) ? source : WithFallback(others, Data.OtherPoints);

			OctreeNeighborSearch search = null;
			await PcgWorkerScheduler.RunWithProgressAsync(this, () =>
			{
				search = new OctreeNeighborSearch(source, neighbors, radius, scale, coincident, selfPrune, center, size, address, ct);
			}, ct);
			await PcgWorkerScheduler.RunIndexedWithProgressAsync(this, search.BlockCount, search.MarkExternal, ct);

			int count = legacy ? 1 : math.max(1, source.Count);
			var results = new PcgElementLease<PcgPointCloud>[count];
			var near = new PcgElementLease<PcgPointCloud>[count];
			try
			{
				for (int i = 0; i < count; i++)
				{
					var origin = source.Count == 0 ? null : source[i];
					results[i] = RentElement<PcgPointCloud>(nameof(Results), origin);
					near[i] = RentElement<PcgPointCloud>(nameof(NearPoints), origin);
				}

				await PcgWorkerScheduler.RunWithProgressAsync(this, () =>
				{
					search.PruneAccepted();
					Split(source, search.Near, results, near, ct);
				}, ct);

				ct.ThrowIfCancellationRequested();
				Results.Release();
				NearPoints.Release();
				for (int i = 0; i < count; i++)
				{
					results[i].Publish();
					near[i].Publish();
				}
				_previewBounds = search.Bounds;
				_previewRadius = radius;
				_previewScale = scale;
			}
			finally
			{
				for (int i = 0; i < count; i++)
				{
					results[i]?.Dispose();
					near[i]?.Dispose();
				}
			}
		}

		private static IReadOnlyList<PcgElement> WithFallback(PcgInputElements input, PcgPointCloud fallback)
		{
			if (input.State == PcgInputState.Unconnected && fallback != null)
			{
				return new[] { PcgElement.Create(fallback) };
			}
			return input.Elements;
		}

		private static void Split(IReadOnlyList<PcgElement> source, bool[] flags,
			PcgElementLease<PcgPointCloud>[] results, PcgElementLease<PcgPointCloud>[] near, CancellationToken ct)
		{
			var acceptedRows = new List<int>();
			var nearRows = new List<int>();
			int index = 0;
			for (int i = 0; i < source.Count; i++)
			{
				var cloud = (PcgPointCloud)source[i].Data;
				acceptedRows.Clear();
				nearRows.Clear();
				for (int row = 0; row < cloud.Count; row++)
				{
					if ((index & 1023) == 0)
					{
						ct.ThrowIfCancellationRequested();
					}
					(flags[index++] ? nearRows : acceptedRows).Add(row);
				}

				int target = results.Length == 1 ? 0 : i;
				results[target].Value.AppendRows(cloud, acceptedRows);
				near[target].Value.AppendRows(cloud, nearRows);
			}
		}

		public override void DrawPreview(Transform transform)
		{
			var options = GetGizmosOptions();
			var selected = ShowResults ? Results : NearPoints;
			var color = Gizmos.color;
			var matrix = Gizmos.matrix;
			try
			{
				Gizmos.color = options.Color;
				Gizmos.matrix = transform.localToWorldMatrix;
				var bounds = _previewBounds.size.x > 0f ? _previewBounds : new Bounds(Data.WorldCenter, Vector3.one * Data.WorldSize);
				Gizmos.DrawWireCube(bounds.center, bounds.size);
				if (IsEmpty)
				{
					return;
				}

				int remaining = 64;
				foreach (var element in selected.Collection.Elements)
				{
					var cloud = (PcgPointCloud)element.Data;
					for (int i = 0; i < cloud.Count && remaining > 0; i++, remaining--)
					{
						var point = cloud[i];
						float radius = _previewScale ? _previewRadius * math.abs(point.Scale) : _previewRadius;
						Gizmos.DrawWireSphere(point.Position, radius);
					}
					if (remaining == 0)
					{
						break;
					}
				}
			}
			finally
			{
				Gizmos.matrix = matrix;
				Gizmos.color = color;
			}

			GizmosUtility.DrawPoints(selected.Collection, options, transform);
		}
	}
}

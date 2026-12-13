using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using PCG.Attributes;
using PCG.Exec;
using PCG.Instances;
using PCG.Points;
using PCG.Utilities;
using Unity.Mathematics;
using UnityEngine;

namespace PCG.BRG
{
	internal sealed class BrgGrouping
	{
		private readonly Dictionary<GameObject, BrgHierarchyData> _byPrefab = new();
		private readonly Dictionary<PcgAssetRef, GameObject> _assets = new();
		private int _firstInvalid;

		public readonly List<BrgInstanceData> Results = new();
		public int Count { get; private set; }
		public int Invalid { get; private set; }
		public string Info => $"Items {Count} · Prototypes {Results.Count} · Invalid references {Invalid}";

		public async UniTask AddCloud(PcgPointCloud cloud, GameObject prefab, string selector, OperationScope scope, CancellationToken ct)
		{
			if (cloud == null || !cloud.IsValid())
			{
				throw new InvalidOperationException($"BRG cloud at row {Count} is invalid.");
			}
			var scales = cloud.Attributes.GetColumn<float3>(PcgPointAttributes.Scale3);
			var references = string.IsNullOrEmpty(selector) ? null
				: cloud.Attributes.GetManagedColumn<PcgAssetRef>(selector)
					?? throw new InvalidOperationException($"BRG cannot find the AssetRef column '{selector}'.");
			for (int i = 0; i < cloud.Count; i++)
			{
				if (references != null)
				{
					var reference = references.Values[i];
					if (!_assets.TryGetValue(reference, out prefab))
					{
						prefab = PcgAssetRefs.Resolve(reference) as GameObject;
						_assets.Add(reference, prefab);
					}
				}
				Add(prefab, cloud[i], scales?.Values[i] ?? new float3(1f));
				if (scope.ShouldYield(ct: ct))
				{
					await scope.YieldAsync(ct);
				}
			}
		}

		public BrgHierarchyData Add(GameObject prefab, PointData point, float3 scale)
		{
			if (prefab == null)
			{
				if (Invalid == 0)
				{
					_firstInvalid = Count;
				}
				Invalid++;
				return null;
			}
			if (!_byPrefab.TryGetValue(prefab, out var batch))
			{
				batch = new BrgHierarchyData { Prefab = prefab };
				_byPrefab.Add(prefab, batch);
				Results.Add(batch);
			}
			var points = batch.Points;
			points.Add(point);
			points.Attributes.EnsureColumn<float3>(PcgPointAttributes.Scale3).Values[points.Count - 1] = scale;
			Count++;
			return batch;
		}

		public UniTask AddBatch(BrgInstanceData batch, OperationScope scope, CancellationToken ct)
		{
			ct.ThrowIfCancellationRequested();
			if (batch is BrgHierarchyData { Parts: { Length: > 0 } } hierarchy)
			{
				if (hierarchy.Points == null || !hierarchy.Points.IsValid() || hierarchy.Prefab == null)
				{
					throw new InvalidOperationException($"BRG hierarchy batch at row {Count} is invalid.");
				}
				Results.Add(hierarchy);
				Count = checked(Count + hierarchy.Points.Count);
				return UniTask.CompletedTask;
			}
			return AddCloud(batch?.Points, batch?.Prefab, null, scope, ct);
		}

		public void Validate(CancellationToken ct)
		{
			ct.ThrowIfCancellationRequested();
			if (Invalid != 0)
			{
				throw new InvalidOperationException($"BRG found {Invalid} missing or invalid prefab references. First invalid row {_firstInvalid}.");
			}
		}
	}
}

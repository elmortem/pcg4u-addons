using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using PCG.Collections;
using PCG.Exec;
using PCG.GraphModel;
using PCG.Instances;
using PCG.Utilities;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace PCG.BRG
{
	public class GameObjectToBrgNodeExecutor : PcgAsyncPreviewNodeExecutor<GameObjectToBrgNode>, INodeInfo
	{
		public PcgOutput<List<BrgInstanceData>> Results;

		private readonly List<GameObject> _resolved = new();
		private BrgLodPreview[] _preview = Array.Empty<BrgLodPreview>();
		private Matrix4x4 World => Graph.Root.GetHostTransform() is Transform t ? t.localToWorldMatrix : Matrix4x4.identity;
		public override bool CanCache => false;
		public override bool IsEmpty => Results.Value == null;
		public bool HasNodeInfo => NodeInfo != null;
		public string NodeInfo { get; private set; }

		public override int GetVersionSalt()
		{
			int hash = Dependencies(null);
			return GetInputPort(nameof(Data.Instances)).IsConnected ? hash ^ PcgExternalInvalidation.VolatileSalt : hash;
		}

		public override void CollectExternalObjects(List<Object> result)
		{
			Dependencies(result);
		}

		private int Dependencies(List<Object> objects)
		{
			var host = Graph.Root.GetHostTransform();
			if (host != null)
			{
				objects?.Add(host);
				objects?.Add(host.gameObject);
			}
			int hash = BrgDependencies.Mix(World.GetHashCode(), BrgDependencies.Asset(GraphicsSettings.currentRenderPipeline, objects));
			if (GetInputPort(nameof(Data.Instances)).IsConnected)
			{
				foreach (var prefab in _resolved)
				{
					hash = BrgDependencies.Mix(hash, BrgDependencies.Hash(prefab, objects));
				}
				return hash;
			}
			var used = new HashSet<GameObject>();
			foreach (var instance in Data.Instances)
			{
				if (instance != null && used.Add(instance.Prefab))
				{
					hash = BrgDependencies.Mix(hash, BrgDependencies.Hash(instance.Prefab, objects));
				}
			}
			return hash;
		}

		protected override async UniTask DoComputeAsync(CancellationToken ct)
		{
			ct.ThrowIfCancellationRequested();
			var grouping = new BrgGrouping();
			var preview = Array.Empty<BrgLodPreview>();
			string selector = GetInputValue(nameof(Data.ColorSelector), Data.ColorSelector);
			float cellSize = GetInputValue(nameof(Data.CellSize), Data.CellSize);
			int maxItems = GetInputValue(nameof(Data.MaxItems), Data.MaxItems);
			bool hierarchy = Data.Prototype == BrgPrototypeMode.RendererHierarchy;
			bool advanced = hierarchy || !string.IsNullOrEmpty(selector) || Data.ShadowMode != BrgShadowMode.UseRenderer ||
				cellSize != 64 || maxItems != 1024;
			if (Data.Enabled)
			{
				if (!float.IsFinite(cellSize) || cellSize <= 0 || maxItems <= 0)
				{
					throw new ArgumentException($"{Address.ToKey()} BRG needs positive Cell Size and Max Items.");
				}
				using var scope = OperationScope.Start(this);
				var input = GetInputElements<GameObjectInstanceData>(nameof(Data.Instances));
				bool local = input.State == PcgInputState.Unconnected;
				int count = local ? Data.Instances.Count : input.Count;
				for (int row = 0; row < count; row++)
				{
					var instance = local ? Data.Instances[row] : (GameObjectInstanceData)input.Elements[row].Data;
					if (instance == null)
					{
						throw new InvalidOperationException($"{Address.ToKey()} Missing BRG instance at row {row}.");
					}
					var batch = grouping.Add(instance.Prefab, instance.Point, instance.Scale3);
					if (advanced && batch != null)
					{
						float4 color = new(1);
						if (!string.IsNullOrEmpty(selector))
						{
							var attributes = instance.Attributes;
							if (!attributes.Columns.TryGetValue(selector, out var column) ||
								column is not global::PCG.Attributes.PcgAttributeColumn<float4> colors || colors.Count == 0 ||
								!math.all(math.isfinite(colors.Values[0])))
							{
								throw new InvalidOperationException($"{Address.ToKey()} BRG instance row {row} needs a finite Float4 attribute '{selector}'.");
							}
							color = colors.Values[0];
						}
						batch.Points.Attributes.EnsureColumn<float4>(BrgHierarchyData.ColorColumn).Values[batch.Points.Count - 1] = color;
						batch.CellSize = cellSize;
						batch.MaxItems = maxItems;
					}
					await scope.Step(ct: ct);
				}
			}

			NodeInfo = grouping.Info;
			grouping.Validate(ct);
			_resolved.Clear();
			foreach (var batch in grouping.Results)
			{
				_resolved.Add(batch.Prefab);
			}
			if (advanced && grouping.Count > 0)
			{
				int version = Dependencies(null);
				var materials = new HashSet<Material>();
				preview = new BrgLodPreview[grouping.Results.Count];
				var world = World;
				int capacity = global::BRG.BrgHierarchyRenderer.Capacity();
				for (int i = 0; i < preview.Length; i++)
				{
					var batch = (BrgHierarchyData)grouping.Results[i];
					BrgRendererSnapshot.Capture(batch, Data.Prototype, Data.ShadowMode, Address.ToKey(), ct);
					foreach (var part in batch.Parts)
					{
						materials.Add(part.Material);
					}
					preview[i] = new BrgLodPreview(batch, world, capacity);
				}
				await PcgWorkerScheduler.RunIndexedWithProgressAsync(this, preview.Length, i => preview[i].Build(ct), ct);
				long triangles = 0;
				int blocks = 0;
				foreach (var part in preview)
				{
					triangles += part.Triangles;
					blocks += part.Blocks;
				}
				if (version != Dependencies(null))
				{
					throw new OperationCanceledException("BRG renderer dependencies changed during the conversion.");
				}
				NodeInfo += $" · Materials {materials.Count} · Blocks {blocks} · Triangles (all LODs) {triangles}";
			}
			ct.ThrowIfCancellationRequested();
			_preview = preview;
			Results.Value = grouping.Results;
		}

		public override void DrawPreview(Transform transform)
		{
			if (IsEmpty)
			{
				return;
			}
			if (_preview.Length > 0)
			{
				var color = Gizmos.color;
				var matrix = Gizmos.matrix;
				try
				{
					Gizmos.matrix = Matrix4x4.identity;
					foreach (var preview in _preview)
					{
						preview.Draw();
					}
				}
				finally
				{
					Gizmos.color = color;
					Gizmos.matrix = matrix;
				}
				return;
			}
			var options = GetGizmosOptions();
			foreach (var batch in Results.Value)
			{
				GizmosUtility.DrawPoints(batch.Points.Points, options, transform);
			}
		}
	}
}

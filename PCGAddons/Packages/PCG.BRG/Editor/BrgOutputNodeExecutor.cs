using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using PCG.Exec;
using PCG.GraphModel;
using PCG.Instances;
using PCG.Points;
using PCG.Utilities;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PCG.BRG
{
	public sealed class BrgOutputNodeExecutor : PcgAsyncPreviewNodeExecutor<BrgOutputNode>, IInstancesNode, INodeInfo
	{
		public PcgOutput<List<BrgInstanceData>> Results;

		private readonly List<BrgPreview> _preview = new();
		private readonly List<GameObject> _prototypes = new();
		private ComputeShader _shader;
		private int? _initialDependencies;
		private static readonly int DynamicSalt = PcgExternalInvalidation.VolatileSalt;
		private IInstanceMakerContainer Container => Graph?.Root.Host as IInstanceMakerContainer;
		private Transform Host => Graph.Root.GetHostTransform();
		private Matrix4x4 HostMatrix => Host == null ? Matrix4x4.identity : Host.localToWorldMatrix;

		public override bool CanCache => false;
		public override bool IsEmpty => Results.Value == null;
		public bool HasNodeInfo => NodeInfo != null;
		public string NodeInfo { get; private set; }

		public static ComputeShader DefaultMemcpy => AssetDatabase.LoadAssetAtPath<ComputeShader>(
			"Packages/com.elmortem.brg/Resources/SampleMemcpy.compute");

		private bool Connected(string port) => GetInputPort(port)?.IsConnected == true;

		public override int GetVersionSalt()
		{
			int hash = HostMatrix.GetHashCode();
			if (Data.Mode == BrgOutputMode.Points)
			{
				hash = BrgDependencies.Mix(hash, BrgDependencies.Hash(Data.Prefab));
			}
			else if (!Connected(nameof(Data.Batches)))
			{
				foreach (var batch in Data.Batches)
				{
					hash = BrgDependencies.Mix(hash, BrgDependencies.Hash(batch?.Prefab));
				}
			}
			hash = BrgDependencies.Mix(hash, BrgDependencies.Asset(Data.Memcpy != null ? Data.Memcpy : DefaultMemcpy));
			if (Connected(nameof(Data.Batches)) || Connected(nameof(Data.Memcpy)) || Connected(nameof(Data.Prefab))
				|| Connected(nameof(Data.PrefabSelector)) || !string.IsNullOrEmpty(Data.PrefabSelector))
			{
				hash = BrgDependencies.Mix(hash, DynamicSalt);
				if (_initialDependencies.HasValue)
				{
					hash ^= ResolvedHash() ^ _initialDependencies.Value;
				}
			}
			return hash;
		}

		private int ResolvedHash(List<Object> objects = null)
		{
			int hash = BrgDependencies.Asset(_shader, objects);
			foreach (var prefab in _prototypes)
			{
				hash = BrgDependencies.Mix(hash, BrgDependencies.Hash(prefab, objects));
			}
			return hash;
		}

		public override void CollectExternalObjects(List<Object> result)
		{
			if (Host != null)
			{
				result.Add(Host);
				result.Add(Host.gameObject);
			}
			ResolvedHash(result);
			if (Data.Prefab != null && !_prototypes.Contains(Data.Prefab))
			{
				BrgDependencies.Hash(Data.Prefab, result);
			}
		}

		protected override async UniTask DoComputeAsync(CancellationToken ct)
		{
			int version = EffectiveVersion;
			string key = Address.ToKey();
			var grouping = new BrgGrouping();
			bool enabled = GetInputValue(nameof(Data.Enabled), Data.Enabled);
			if (enabled)
			{
				using var scope = OperationScope.Start(this);
				if (Data.Mode == BrgOutputMode.Points)
				{
					await CollectPoints(grouping, scope, ct);
				}
				else
				{
					await CollectBatches(grouping, scope, ct);
				}
			}
			NodeInfo = grouping.Info;
			grouping.Validate(ct);

			var container = Container;
			bool publish = container != null && (PcgComputeSystem.IsGeneratingFor(this) || IsPreviewGlobal || IsPreviewLocal);
			var preview = new List<BrgPreview>();
			if (grouping.Count > 0)
			{
				var shader = GetInputValue(nameof(Data.Memcpy), Data.Memcpy);
				if (!Connected(nameof(Data.Memcpy)) && shader == null)
				{
					shader = DefaultMemcpy;
				}
				_shader = shader;
				_prototypes.Clear();
				foreach (var batch in grouping.Results)
				{
					_prototypes.Add(batch.Prefab);
				}
				var matrix = HostMatrix;
				int dependencies = ResolvedHash();
				_initialDependencies ??= dependencies;
				var submission = new BrgSubmission(shader,
					() => EffectiveVersion == version && HostMatrix.Equals(matrix) && dependencies == ResolvedHash());
				submission.AddRange(grouping.Results);
				await submission.PrepareAsync(key, matrix, ct);
				foreach (var block in submission.Blocks)
				{
					preview.Add(new BrgPreview(block));
				}
				foreach (var block in submission.Spatial)
				{
					preview.Add(new BrgPreview(block));
				}
				NodeInfo = $"{grouping.Info} · {preview.Count} blocks";
				if (publish)
				{
					string group = GetInputValue(nameof(Data.Group), Data.Group);
					BrgMakerRegistration.Ensure(container);
					container.Begin();
					try
					{
						await container.AddInstances(key, group, submission, ct);
						if (!container.HasOwnedObjects(key))
						{
							throw new InvalidOperationException("BRG Output could not register its containers with the host.");
						}
					}
					finally
					{
						container.End();
					}
				}
			}
			else if (publish && container.HasOwnedObjects(key))
			{
				await container.RemoveInstances(key, ct);
			}

			_preview.Clear();
			_preview.AddRange(preview);
			Results.Value = grouping.Results;
		}

		private async UniTask CollectPoints(BrgGrouping grouping, OperationScope scope, CancellationToken ct)
		{
			if (Connected(nameof(Data.Batches)))
			{
				throw new InvalidOperationException("Disconnect Batches before using BRG Points mode.");
			}
			var prefab = GetInputValue(nameof(Data.Prefab), Data.Prefab);
			var selector = GetInputValue(nameof(Data.PrefabSelector), Data.PrefabSelector);
			if ((!string.IsNullOrEmpty(selector) || Connected(nameof(Data.PrefabSelector)))
				&& (prefab != null || Connected(nameof(Data.Prefab))))
			{
				throw new InvalidOperationException("BRG Points mode takes either Prefab or PrefabSelector.");
			}
			var input = GetInputElements<PcgPointCloud>(nameof(Data.Points));
			if (input.State == PcgInputState.Unconnected && Data.Points != null)
			{
				await grouping.AddCloud(Data.Points, prefab, selector, scope, ct);
			}
			foreach (var element in input.Elements)
			{
				await grouping.AddCloud((PcgPointCloud)element.Data, prefab, selector, scope, ct);
			}
		}

		private async UniTask CollectBatches(BrgGrouping grouping, OperationScope scope, CancellationToken ct)
		{
			if (Connected(nameof(Data.Points)) || Connected(nameof(Data.Prefab)) || Connected(nameof(Data.PrefabSelector)))
			{
				throw new InvalidOperationException("Disconnect Points, Prefab and PrefabSelector before using BRG Batches mode.");
			}
			var input = GetInputElements<BrgInstanceData>(nameof(Data.Batches));
			if (input.State == PcgInputState.Unconnected)
			{
				foreach (var batch in Data.Batches)
				{
					await grouping.AddBatch(batch, scope, ct);
				}
			}
			foreach (var element in input.Elements)
			{
				var batch = (BrgInstanceData)element.Data;
				await grouping.AddBatch(batch, scope, ct);
			}
		}

		public async UniTask ClearInstancesAsync(CancellationToken ct = default)
		{
			var container = Container;
			if (container != null)
			{
				await container.RemoveInstances(Address.ToKey(), ct);
			}
			_preview.Clear();
			LastComputedVersion = 0;
		}

		public override void DrawPreview(Transform transform)
		{
			foreach (var block in _preview)
			{
				block.Draw();
			}
		}
	}
}

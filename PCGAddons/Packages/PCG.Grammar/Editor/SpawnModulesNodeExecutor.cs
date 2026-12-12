using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using PCG.Exec;
using PCG.GraphModel;
using PCG.Instances;
using PCG.Points;
using PCG.Splines;
using PCG.Utilities;
using Unity.Mathematics;
using UnityEngine;

namespace PCG.Grammar.Editors
{
	public sealed class SpawnModulesNodeExecutor : PcgAsyncPreviewNodeExecutor<SpawnModulesNode>, IInstancesNode, INodeInfo
	{
		public PcgOutput<List<GameObjectInstanceData>> Results;
		public PcgOutput<PcgPointCloud> Unmatched;
		private IInstanceMakerContainer Container => Graph?.Host as IInstanceMakerContainer;
		public override bool IsEmpty => Results.Value == null || Unmatched.Value == null;
		public bool HasNodeInfo => !IsEmpty;
		public string NodeInfo => $"Instances {Results.Value?.Count} · Unmatched {Unmatched.Value?.Count}";

		public override int GetVersionSalt()
		{
			return GrammarModules.Hash(Data.ModuleSet == null ? Data.Modules : Data.ModuleSet.Modules);
		}

		public override void CollectExternalObjects(List<Object> result)
		{
			if (Data.ModuleSet != null)
			{
				result.Add(Data.ModuleSet);
			}
			foreach (var module in Data.ModuleSet == null ? Data.Modules : Data.ModuleSet.Modules)
			{
				if (module.Prefab != null)
				{
					result.Add(module.Prefab);
				}
			}
		}

		protected override async UniTask DoComputeAsync(CancellationToken ct)
		{
			var results = new List<GameObjectInstanceData>();
			using var unmatched = Unmatched.RentLease(0);
			if (Data.Enabled)
			{
				var set = GetInputValue(nameof(Data.ModuleSet), Data.ModuleSet);
				var modules = set == null ? Data.Modules : set.Modules;
				var prefabs = new GameObject[modules.Count];
				var indices = new Dictionary<int, int>();
				for (int i = 0; i < modules.Count; i++)
				{
					var module = modules[i];
					prefabs[i] = module.Prefab;
					int hash = GrammarPart.StableHash(module.Symbol);
					if (string.IsNullOrEmpty(module.Symbol) || !indices.TryAdd(hash, i))
					{
						indices[hash] = -1;
					}
				}
				using var scope = OperationScope.Start(this);
				foreach (var cloud in GetInputValues(nameof(Data.Points), Data.Points))
				{
					if (cloud == null)
					{
						continue;
					}
					var hashes = cloud.Attributes.GetColumn<int>("symbolHash");
					var symbols = cloud.Attributes.GetColumn<int>("symbol");
					var scales = cloud.Attributes.GetColumn<float3>(PcgPointAttributes.Scale3);
					for (int i = 0; i < cloud.Count; i++)
					{
						int index = symbols?.Values[i] ?? -1;
						if (hashes != null && !indices.TryGetValue(hashes.Values[i], out index))
						{
							index = -1;
						}
						if (index < 0 || index >= prefabs.Length || prefabs[index] == null)
						{
							unmatched.Value.AppendFrom(cloud, i);
						}
						else
						{
							results.Add(new GameObjectInstanceData
							{
								Prefab = prefabs[index],
								Point = cloud[i],
								Scale3 = scales?.Values[i] ?? new float3(1f)
							});
						}
						if (scope.ShouldYield(ct: ct))
						{
							await scope.YieldAsync(ct);
						}
					}
				}
			}
			ct.ThrowIfCancellationRequested();
			Results.Value = results;
			unmatched.Publish();
			var container = Container;
			if (container == null || Data.Enabled && !(PcgGenerationScope.IsGeneratingFor(this) || IsPreviewLocal || IsPreviewGlobal))
			{
				return;
			}
			var key = Address.ToKey();
			if (container.HasOwnedObjects(key))
			{
				await container.RemoveInstances(key, ct);
			}
			if (Data.DataOnly || results.Count == 0)
			{
				return;
			}
			container.Begin();
			try
			{
				await container.AddInstances(key, null, results, ct);
			}
			finally
			{
				container.End();
			}
		}

		public async UniTask ClearInstancesAsync(CancellationToken ct = default)
		{
			var container = Container;
			if (container != null && container.HasOwnedObjects(Address.ToKey()))
			{
				await container.RemoveInstances(Address.ToKey(), ct);
			}
			LastComputedVersion = 0;
		}

		public override void DrawPreview(Transform transform)
		{
			GizmosUtility.DrawPoints(this, Unmatched.Value, GetGizmosOptions(), transform);
		}
	}
}

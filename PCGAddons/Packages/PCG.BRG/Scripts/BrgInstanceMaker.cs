using System.Collections.Generic;
using System.Threading;
using BRG;
using Cysharp.Threading.Tasks;
using PCG.Instances;
using PCG.Utilities;
using UnityEngine;

namespace PCG.BRG
{
	public class BrgInstanceMaker : InstanceMakerBase
	{
		public ComputeShader MemcpyShader;

		public override async UniTask<bool> TryAdd(string ownerKey, string groupName,
			IEnumerable<InstanceData> instances, CancellationToken ct = default)
		{
			if (instances == null)
			{
				return false;
			}
			if (instances is not BrgSubmission submission)
			{
				submission = new BrgSubmission(MemcpyShader);
				foreach (var instance in instances)
				{
					if (instance is BrgInstanceData batch)
					{
						submission.Add(batch);
					}
				}
				if (submission.Count == 0)
				{
					return false;
				}
				await submission.PrepareAsync(ownerKey, transform.localToWorldMatrix, ct);
			}

			using var scope = OperationScope.Start(ownerKey);
			var staged = new List<GameObject>(submission.Blocks.Count);
			try
			{
				foreach (var block in submission.Blocks)
				{
					ct.ThrowIfCancellationRequested();
					var prototype = block.Prototype;
					var go = new GameObject($"BRG_{prototype.Name}_{block.Offset / BrgBlock.Capacity}");
					go.SetActive(false);
					staged.Add(go);
					var container = go.AddComponent<BrgContainer>();
					container.Mesh = prototype.Mesh;
					container.Material = prototype.Material;
					container.Memcpy = submission.Memcpy;
					container.Items = block.Items;
					await scope.Step(maxSteps: 1, ct: ct);
				}

				foreach (var block in submission.Spatial)
				{
					ct.ThrowIfCancellationRequested();
					var go = new GameObject($"BRG_{block.Cell.x}_{block.Cell.y}_{staged.Count}");
					go.SetActive(false);
					staged.Add(go);
					var renderer = go.AddComponent<BrgHierarchyRenderer>();
					renderer.Parts = block.Parts;
					renderer.Items = block.Items;
					renderer.BlockBounds = block.Bounds;
					await scope.Step(maxSteps: 1, ct: ct);
				}

				submission.CheckCurrent(ct);
				var previous = Items.FindAll(item => item.OwnerKey == ownerKey);
				if (staged.Count > 0)
				{
					var parent = GetParent(groupName);
					foreach (var go in staged)
					{
						go.transform.SetParent(parent, false);
						go.SetActive(true);
					}
					Items.Add(new ObjectsItem
					{
						OwnerKey = ownerKey,
						GroupName = groupName,
						Parent = parent,
						Objects = staged
					});
				}
				RemoveItems(previous);
				staged = null;
				PcgEditorBridge.SetDirty(this);
				return true;
			}
			finally
			{
				if (staged != null)
				{
					foreach (var go in staged)
					{
						DestroyImmediate(go);
					}
				}
			}
		}

		public override UniTask Remove(string ownerKey, CancellationToken ct = default)
		{
			ct.ThrowIfCancellationRequested();
			RemoveItems(Items.FindAll(item => item.OwnerKey == ownerKey));
			PcgEditorBridge.SetDirty(this);
			return UniTask.CompletedTask;
		}

		private void RemoveItems(List<ObjectsItem> previous)
		{
			foreach (var item in previous)
			{
				foreach (var go in item.Objects)
				{
					if (go != null)
					{
						DestroyImmediate(go);
					}
				}
				Items.Remove(item);
				if (item.Parent != null && item.Parent != Parent && item.Parent != transform
					&& item.Parent.childCount == 0 && Groups.Remove(item.Parent))
				{
					DestroyImmediate(item.Parent.gameObject);
				}
			}
		}
	}
}

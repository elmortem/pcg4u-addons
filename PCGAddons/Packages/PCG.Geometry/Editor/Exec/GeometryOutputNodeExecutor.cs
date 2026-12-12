using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using PCG.Exec;
using PCG.Instances;
using PCG.Splines;
using PCG.Utilities;
using UnityEngine;

namespace PCG.Geometry
{
	public sealed class GeometryOutputNodeExecutor : PcgAsyncPreviewNodeExecutor<GeometryOutputNode>, INodeInfo, IInstancesNode
	{
		public PcgOutput<List<MeshInstanceData>> Results;

		private IInstanceMakerContainer Container => Graph?.Host as IInstanceMakerContainer;

		public override bool IsEmpty => Results.Value == null || Results.Value.Count == 0;
		public bool HasNodeInfo => !IsEmpty && (IsComputed || IsComputing);
		public string NodeInfo => $"Meshes {Results.Value.Count}";

		protected override async UniTask DoComputeAsync(CancellationToken ct)
		{
			var results = new List<MeshInstanceData>();
			if (Data.Enabled)
			{
				var inputs = GetInputValues<GeometryMesh>(nameof(Data.Geometry));
				string name = GetInputValue(nameof(Data.Name), Data.Name);
				var palette = new Material[]
				{
					GetInputValue(nameof(Data.Material), Data.Material),
					GetInputValue(nameof(Data.CapMaterial), Data.CapMaterial),
					GetInputValue(nameof(Data.InteriorMaterial), Data.InteriorMaterial),
					GetInputValue(nameof(Data.BevelMaterial), Data.BevelMaterial),
					GetInputValue(nameof(Data.PanelTopMaterial), Data.PanelTopMaterial),
					GetInputValue(nameof(Data.PanelEdgeMaterial), Data.PanelEdgeMaterial)
				};
				if (Data.ExtraMaterials.Count > 0)
				{
					int start = palette.Length;
					Array.Resize(ref palette, start + Data.ExtraMaterials.Count);
					Data.ExtraMaterials.CopyTo(palette, start);
				}
				bool collider = GetInputValue(nameof(Data.Collider), Data.Collider);
				var slots = GeometryMaterials.Slots(palette);
				var groups = new int[inputs.Length][][];
				if (Array.Exists(slots, slot => slot != 0))
				{
					await PcgWorkerScheduler.RunIndexedWithProgressAsync(this, inputs.Length, i =>
					{
						var work = new GeometryWork(ct, () => PcgComputeSystem.ReportProgress(this));
						groups[i] = GeometryMaterials.Group(inputs[i], slots, work);
					}, ct);
				}
				using var scope = OperationScope.Start(this);
				for (int i = 0; i < inputs.Length; i++)
				{
					var mesh = inputs[i];
					if (mesh != null && mesh.Count > 0)
					{
						GeometryMaterials.Append(results, mesh, name, collider, palette, groups[i]);
					}
					await scope.Step(ct: ct);
				}
			}
			Results.Value = results;
			var container = Container;
			if (container == null || !(PcgGenerationScope.IsGeneratingFor(this) || IsPreviewLocal || IsPreviewGlobal))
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
			if ((Data.DataOnly || Container == null) && !IsEmpty)
			{
				foreach (var mesh in GetInputValues<GeometryMesh>(nameof(Data.Geometry)))
				{
					if (mesh != null)
					{
						GeometryPreview.Draw(mesh, GetGizmosOptions().Color);
					}
				}
			}
		}
	}
}

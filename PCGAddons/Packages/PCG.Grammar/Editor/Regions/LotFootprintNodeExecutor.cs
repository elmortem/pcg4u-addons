using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using PCG.Exec;
using PCG.GraphModel;
using PCG.Polygons;
using PCG.Polygons.Utilities;
using Unity.Mathematics;
using UnityEngine;

namespace PCG.Grammar.Editors
{
	public sealed class LotFootprintNodeExecutor : PcgAsyncPreviewNodeExecutor<LotFootprintNode>, INodeInfo
	{
		public PcgOutput<RegionSet> Regions;
		public PcgOutput<RegionSet> Incomplete;
		public override bool IsEmpty => Regions.Value == null || Incomplete.Value == null;
		public bool HasNodeInfo => !IsEmpty;
		public string NodeInfo => $"Footprints {Regions.Value?.Count} · Rejected {Incomplete.Value?.Count}";

		protected override async UniTask DoComputeAsync(CancellationToken ct)
		{
			bool standalone = Data.Mode == GrammarFootprintMode.Outline;
			var lots = standalone ? null : GetInputValue(nameof(Data.Lots), Data.Lots);
			var roads = standalone ? null : GetInputValue(nameof(Data.Roads), Data.Roads);
			float plane = standalone ? GetInputValue(nameof(Data.PlaneY), Data.PlaneY) : lots?.PlaneY ?? 0;
			if (!float.IsFinite(plane))
			{
				throw new ArgumentException("Plane height must be finite.");
			}
			var outline = Data.Mode == GrammarFootprintMode.InsetLot ? null : Data.Outline.ConvertAll(p => (float2)p).ToArray();
			var program = new GrammarFootprint(outline, GetInputValue(nameof(Data.Scale), Data.Scale),
				GetInputValue(nameof(Data.Offset), Data.Offset), GetInputValue(nameof(Data.Rotation), Data.Rotation),
				standalone ? 0 : GetInputValue(nameof(Data.Setback), Data.Setback), Data.GableEdges.ToArray());
			var pieces = new List<Polygon2D>[standalone ? 1 : lots?.Count ?? 0];
			await PcgWorkerScheduler.RunIndexedWithProgressAsync(this, pieces.Length, i =>
			{
				ct.ThrowIfCancellationRequested();
				pieces[i] = program.Build(lots?.Regions[i], i, roads);
			}, ct);

			var output = new RegionSet { PlaneY = plane };
			var incomplete = new RegionSet { PlaneY = plane };
			await PcgWorkerScheduler.RunWithProgressAsync(this, () =>
			{
				for (int i = 0; i < pieces.Length; i++)
				{
					ct.ThrowIfCancellationRequested();
					if (pieces[i].Count == 0 && !standalone)
					{
						incomplete.Regions.Add(lots.Regions[i].Clone());
						incomplete.Attributes.AppendRow(lots.Attributes, i);
					}
					foreach (var piece in pieces[i])
					{
						if (standalone)
						{
							output.AddRegion(piece);
						}
						else
						{
							output.Regions.Add(piece);
							output.Attributes.AppendRow(lots.Attributes, i);
						}
						output.Attributes.Set("sourceLot", output.Count - 1, i);
					}
				}
			}, ct);
			ct.ThrowIfCancellationRequested();
			Regions.Value = output;
			Incomplete.Value = incomplete;
		}

		public override void DrawPreview(Transform transform)
		{
			var color = GetGizmosOptions().Color;
			var original = Gizmos.matrix;
			try
			{
				Gizmos.matrix = transform.localToWorldMatrix;
				RegionGizmoUtility.Draw(Regions.Value, color, color * 0.5f);
			}
			finally
			{
				Gizmos.matrix = original;
			}
		}
	}
}

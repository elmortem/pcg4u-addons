using System.Threading;
using Cysharp.Threading.Tasks;
using PCG.Exec;
using PCG.GraphModel;
using PCG.Splines;
using PCG.Splines.Tools;
using PCG.Splines.Utilities;
using PCG.Utilities;
using Unity.Mathematics;
using UnityEngine;

namespace PCG.Grammar.Editors
{
	public sealed class DuplicateCrossSectionsNodeExecutor : GrammarFitExecutor<DuplicateCrossSectionsNode>, INodeInfo
	{
		public PcgOutput<PcgSplineSet> Results;
		public PcgOutput<PcgSplineSet> Incomplete;
		public override bool IsEmpty => Results.Value == null || Incomplete.Value == null;
		public bool HasNodeInfo => !string.IsNullOrEmpty(NodeInfo);
		public string NodeInfo { get; private set; }

		protected override async UniTask DoComputeAsync(CancellationToken ct)
		{
			var moduleSet = GetInputValue(nameof(Data.ModuleSet), Data.ModuleSet);
			var modules = moduleSet == null ? Data.Modules : moduleSet.Modules;
			var program = new GrammarProgram(GetInputValue(nameof(Data.Grammar), Data.Grammar), GrammarModules.Snapshot(modules, Data.Axis));
			if (!program.Success)
			{
				NodeInfo = "Error " + program.Errors[0];
				Results.Value = new PcgSplineSet();
				Incomplete.Value = new PcgSplineSet();
				return;
			}

			var settings = Settings();
			var sources = await GrammarSplineSource.Capture(this, GetInputValues(nameof(Data.Splines), Data.Splines),
				ct, GetInputValue(nameof(Data.Seed), Data.Seed), Data.SeedAttribute);
			var vector = (float3)GetInputValue(nameof(Data.ExtrudeVector), Data.ExtrudeVector);
			var attribute = Data.VectorAttribute;
			var layouts = new GrammarLayout[sources.Count];
			var directions = new float3[sources.Count];
			await PcgWorkerScheduler.RunIndexedWithProgressAsync(this, layouts.Length, index =>
			{
				var input = sources[index];
				var column = string.IsNullOrEmpty(attribute) ? null : input.Set.Attributes.GetColumn<float3>(attribute);
				var delta = column == null ? vector : column.Values[input.Row];
				layouts[index] = program.Fit(math.length(delta), input.Seed, settings, ct);
				directions[index] = math.normalizesafe(delta);
			}, ct);

			var output = new PcgSplineSet();
			var incomplete = new PcgSplineSet();
			using var scope = OperationScope.Start(this);
			int stretched = 0;
			string error = null;
			for (int i = 0; i < sources.Count; i++)
			{
				var input = sources[i];
				var layout = layouts[i];
				if (layout.Incomplete)
				{
					incomplete.AppendFrom(input.Set, input.Row);
				}
				if (layout.Overstretched)
				{
					stretched++;
				}
				error ??= layout.Error;
				for (int j = 0; j < layout.Placements.Count; j++)
				{
					AddSection(output, input.Set, input.Row, i, layout, j, directions[i]);
					if (scope.ShouldYield(ct: ct))
					{
						await scope.YieldAsync(ct);
					}
				}
			}
			ct.ThrowIfCancellationRequested();
			Results.Value = output;
			Incomplete.Value = incomplete;
			NodeInfo = error ?? $"Sections: {output.Count} · Incomplete: {incomplete.Count} · Stretch warnings: {stretched}";
			if (error != null || stretched > 0 || incomplete.Count > 0 && !Data.AcceptIncomplete)
			{
				Debug.LogWarning("[Duplicate Cross-Sections] " + NodeInfo);
			}
		}

		public static void AddSection(PcgSplineSet output, PcgSplineSet input, int row, int sourceIndex,
			GrammarLayout layout, int index, float3 direction)
		{
			var placement = layout.Placements[index];
			float offset = placement.Center - 0.5f * placement.Length;
			var copy = SplineCopyUtility.CopySpline(input[row], float4x4.Translate(direction * offset));
			var source = input[row];
			foreach (string key in source.GetFloatDataKeys())
			{
				CopyUnits(source.GetOrCreateFloatData(key), copy.GetOrCreateFloatData(key));
			}
			foreach (string key in source.GetFloat4DataKeys())
			{
				CopyUnits(source.GetOrCreateFloat4Data(key), copy.GetOrCreateFloat4Data(key));
			}
			foreach (string key in source.GetIntDataKeys())
			{
				CopyUnits(source.GetOrCreateIntData(key), copy.GetOrCreateIntData(key));
			}
			foreach (string key in source.GetObjectDataKeys())
			{
				CopyUnits(source.GetOrCreateObjectData(key), copy.GetOrCreateObjectData(key));
			}
			int slot = output.Count;
			output.AppendFrom(input, row, copy);
			output.Attributes.Set(SplineAttributes.SourceSplineIndex, slot, sourceIndex);
			output.Attributes.Set("symbol", slot, placement.Symbol);
			output.Attributes.Set("floorIndex", slot, index);
			output.Attributes.Set("floorHeight", slot, placement.Length);
			output.Attributes.Set("floorOffset", slot, offset);
			output.Attributes.Set("isFirst", slot, index == 0);
			output.Attributes.Set("isFinal", slot, index == layout.Placements.Count - 1);
		}

		private static void CopyUnits<T>(UnityEngine.Splines.SplineData<T> source, UnityEngine.Splines.SplineData<T> copy)
		{
			copy.PathIndexUnit = source.PathIndexUnit;
			copy.DefaultValue = source.DefaultValue;
		}

		public override void DrawPreview(Transform transform)
		{
			if (Results.Value != null)
			{
				Gizmos.color = GetGizmosOptions().Color;
				SplinesGizmoUtility.DrawGizmos(Results.Value.Splines, transform);
			}
		}
	}
}

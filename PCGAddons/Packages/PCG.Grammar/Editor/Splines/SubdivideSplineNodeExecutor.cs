using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using PCG.Exec;
using PCG.GraphModel;
using PCG.Instances;
using PCG.Points;
using PCG.Splines;
using PCG.Splines.Utilities;
using PCG.Utilities;
using UnityEngine;

namespace PCG.Grammar.Editors
{
	public sealed class SubdivideSplineNodeExecutor : GrammarFitExecutor<SubdivideSplineNode>, IPointsCount, IShowResults, INodeInfo
	{
		public PcgOutput<PcgPointCloud> Results;
		public PcgOutput<PcgSplineSet> Incomplete;
		public PcgOutput<List<AttributeRuleEntry>> Rules;
		public bool ShowResults { get; set; } = true;
		public override bool IsEmpty => Results.Value == null || Incomplete.Value == null;
		public int PointsCount => Results.Value?.Count ?? 0;
		public bool HasNodeInfo => !string.IsNullOrEmpty(NodeInfo);
		public string NodeInfo { get; private set; }

		protected override async UniTask DoComputeAsync(CancellationToken ct)
		{
			var moduleSet = GetInputValue(nameof(Data.ModuleSet), Data.ModuleSet);
			var modules = moduleSet == null ? Data.Modules : moduleSet.Modules;
			var axis = Data.Axis;
			var program = new GrammarProgram(GetInputValue(nameof(Data.Grammar), Data.Grammar), GrammarModules.Snapshot(modules, axis));
			if (!program.Success)
			{
				NodeInfo = "Error " + program.Errors[0];
				Results.Rent(0);
				Incomplete.Value = new PcgSplineSet();
				Rules.Value = new List<AttributeRuleEntry>();
				return;
			}

			var settings = Settings();
			var rules = GrammarModules.BuildRules(modules);
			float tolerance = GetInputValue(nameof(Data.PlacementTolerance), Data.PlacementTolerance);
			float corner = GetInputValue(nameof(Data.CornerAngle), Data.CornerAngle);
			var sources = await GrammarSplineSource.Capture(this, GetInputValues(nameof(Data.Splines), Data.Splines),
				ct, GetInputValue(nameof(Data.Seed), Data.Seed), Data.SeedAttribute);
			var layouts = new GrammarSplineLayout[sources.Count];
			await PcgWorkerScheduler.RunIndexedWithProgressAsync(this, layouts.Length, index =>
			{
				var input = sources[index];
				layouts[index] = GrammarSplineSolver.Fit(input.Snapshot, input.Set.Attributes, input.Row, index,
					program, settings, axis, input.Seed, tolerance, corner, ct);
			}, ct);

			using var accepted = Results.RentLease(0);
			var incomplete = new PcgSplineSet();
			string error = null;
			int stretched = 0;
			using var scope = OperationScope.Start(this);
			for (int i = 0; i < layouts.Length; i++)
			{
				var layout = layouts[i];
				if (layout.Incomplete)
				{
					incomplete.AppendFrom(sources[i].Set, sources[i].Row);
				}
				if (layout.Overstretched)
				{
					stretched++;
				}
				error ??= layout.Error;
				if (scope.ShouldYield(ct: ct))
				{
					await scope.YieldAsync(ct);
				}
			}
			await PcgWorkerScheduler.RunWithProgressAsync(this, () =>
			{
				foreach (var layout in layouts)
				{
					ct.ThrowIfCancellationRequested();
					accepted.Value.Append(layout.Points);
				}
			}, ct);
			ct.ThrowIfCancellationRequested();
			accepted.Publish();
			Incomplete.Value = incomplete;
			Rules.Value = rules;
			NodeInfo = error ?? $"Modules: {PointsCount} · Incomplete: {incomplete.Count} · Stretch warnings: {stretched}";
			if (error != null || stretched > 0 || incomplete.Count > 0 && !Data.AcceptIncomplete)
			{
				Debug.LogWarning("[Subdivide Spline] " + NodeInfo);
			}
		}

		public override void DrawPreview(Transform transform)
		{
			if (ShowResults)
			{
				GizmosUtility.DrawPoints(this, Results.Value, GetGizmosOptions(), transform);
			}
			else if (Incomplete.Value != null)
			{
				Gizmos.color = GetGizmosOptions().Color;
				SplinesGizmoUtility.DrawGizmos(Incomplete.Value.Splines, transform);
			}
		}
	}
}

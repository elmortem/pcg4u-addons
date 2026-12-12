using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using PCG.Exec;
using PCG.GraphModel;
using PCG.Instances;
using PCG.Points;
using PCG.Utilities;
using UnityEngine;

namespace PCG.Grammar.Editors
{
	public sealed class SubdivideSegmentNodeExecutor : GrammarFitExecutor<SubdivideSegmentNode>, IPointsCount, IShowResults, INodeInfo
	{
		public PcgOutput<PcgPointCloud> Results;
		public PcgOutput<PcgPointCloud> Incomplete;
		public PcgOutput<List<AttributeRuleEntry>> Rules;
		public bool ShowResults { get; set; } = true;
		public override bool IsEmpty => Results.Value == null || Incomplete.Value == null;
		public int PointsCount => (ShowResults ? Results.Value : Incomplete.Value)?.Count ?? 0;
		public bool HasNodeInfo => !string.IsNullOrEmpty(NodeInfo);
		public string NodeInfo { get; private set; }

		protected override async UniTask DoComputeAsync(CancellationToken ct)
		{
			NodeInfo = null;
			var source = GetInputValues(nameof(Data.Segments), Data.Segments);
			var moduleSet = GetInputValue(nameof(Data.ModuleSet), Data.ModuleSet);
			var modules = moduleSet == null ? Data.Modules : moduleSet.Modules;
			var axis = Data.Axis;
			var parts = GrammarModules.Snapshot(modules, axis);
			var program = new GrammarProgram(GetInputValue(nameof(Data.Grammar), Data.Grammar), parts);
			if (!program.Success)
			{
				NodeInfo = "Error " + program.Errors[0];
				Results.Rent(0);
				Incomplete.Rent(0);
				Rules.Value = new List<AttributeRuleEntry>();
				return;
			}

			var alternatives = new GrammarProgram[Data.Grammars.Count];
			for (int i = 0; i < alternatives.Length; i++)
			{
				alternatives[i] = new GrammarProgram(Data.Grammars[i], parts);
			}
			var rules = GrammarModules.BuildRules(modules);
			var settings = Settings();
			float fallback = GetInputValue(nameof(Data.DefaultLength), Data.DefaultLength);
			int seed = GetInputValue(nameof(Data.Seed), Data.Seed);
			bool flip = GetInputValue(nameof(Data.Flip), Data.Flip);
			string key = Data.SeedAttribute;
			var segments = new List<GrammarSegment>();
			var rows = new List<(PcgPointCloud Cloud, int Row, int Index)>();
			using var scope = OperationScope.Start(this);
			foreach (var cloud in source)
			{
				if (cloud == null)
				{
					continue;
				}
				var indices = alternatives.Length > 0 ? cloud.Attributes.GetColumn<int>("grammarIndex") : null;
				for (int i = 0; i < cloud.Count; i++)
				{
					segments.Add(new GrammarSegment(cloud, i, axis, fallback, flip, seed, key));
					rows.Add((cloud, i, indices?.Values[i] ?? -1));
					if (scope.ShouldYield(ct: ct))
					{
						await scope.YieldAsync(ct);
					}
				}
			}

			var layouts = new GrammarLayout[segments.Count];
			await PcgWorkerScheduler.RunIndexedWithProgressAsync(this, segments.Count, index =>
			{
				var segment = segments[index];
				int selection = rows[index].Index;
				if (selection >= alternatives.Length)
				{
					layouts[index] = new GrammarLayout { Incomplete = true, Error = $"No grammar at index {selection}." };
					return;
				}
				var selected = selection < 0 ? program : alternatives[selection];
				layouts[index] = selected.Fit(segment.Length, segment.Seed, settings, ct);
			}, ct);

			int count = 0;
			int missing = 0;
			int stretched = 0;
			string error = null;
			for (int i = 0; i < layouts.Length; i++)
			{
				var layout = layouts[i];
				count += layout.Placements.Count;
				missing += layout.Incomplete ? 1 : 0;
				stretched += layout.Overstretched ? 1 : 0;
				if (error == null && layout.Error != null)
				{
					error = $"Segment {i}: {layout.Error}";
				}
				if (scope.ShouldYield(ct: ct))
				{
					await scope.YieldAsync(ct);
				}
			}

			using var accepted = Results.RentLease(count);
			using var rejected = Incomplete.RentLease(missing);
			await PcgWorkerScheduler.RunWithProgressAsync(this, () =>
			{
				for (int i = 0; i < layouts.Length; i++)
				{
					ct.ThrowIfCancellationRequested();
					var (cloud, row, selection) = rows[i];
					if (layouts[i].Incomplete)
					{
						rejected.Value.AppendFrom(cloud, row);
					}
					if (layouts[i].Placements.Count > 0)
					{
						var selected = selection < 0 ? program : alternatives[selection];
						segments[i].WriteTo(accepted.Value, cloud, row, selected, layouts[i], axis, ct);
					}
				}
			}, ct);

			ct.ThrowIfCancellationRequested();
			accepted.Publish();
			rejected.Publish();
			Rules.Value = rules;
			NodeInfo = error ?? $"Modules: {count} · Incomplete: {missing}";
			if (stretched > 0)
			{
				NodeInfo += $"\nStretch limit exceeded: {stretched}";
			}
			if (error != null || stretched > 0 || missing > 0 && !Data.AcceptIncomplete)
			{
				Debug.LogWarning("[Subdivide Segment] " + NodeInfo);
			}
		}

		public override void DrawPreview(Transform transform)
		{
			GizmosUtility.DrawPoints(this, ShowResults ? Results.Value : Incomplete.Value, GetGizmosOptions(), transform);
		}
	}
}

using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using PCG.Exec;
using PCG.GraphModel;
using PCG.Points;
using PCG.Polygons;
using PCG.Utilities;
using UnityEngine;

namespace PCG.Grammar.Editors
{
	public sealed class AssignDefinitionNodeExecutor : PcgAsyncPreviewNodeExecutor<AssignDefinitionNode>, IPointsCount, IShowResults, INodeInfo
	{
		public PcgOutput<PcgPointCloud> Results;
		public PcgOutput<PcgPointCloud> Slots;
		public PcgOutput<RegionSet> Footprint;
		public PcgOutput<PcgPointCloud> Incomplete;
		public PcgOutput<ModuleSet> Modules;
		public override bool IsEmpty => Slots.Value == null || Results.Value == null || Incomplete.Value == null || Footprint.Value == null;
		public bool ShowResults { get; set; } = true;
		public int PointsCount => (ShowResults ? Results.Value : Incomplete.Value)?.Count ?? 0;
		public bool HasNodeInfo => !string.IsNullOrEmpty(NodeInfo);
		public string NodeInfo { get; private set; }

		public override int GetVersionSalt()
		{
			var definition = Data.Definition;
			if (definition == null)
			{
				return 0;
			}
			unchecked
			{
				int hash = GrammarPart.StableHash(definition.Grammar);
				hash = hash * 397 ^ definition.Width.GetHashCode();
				hash = hash * 397 ^ definition.Miter.GetHashCode();
				hash = hash * 397 ^ (int)definition.Alignment;
				hash = hash * 397 ^ (int)definition.Remainder;
				if (definition.Modules != null)
				{
					hash = hash * 397 ^ GrammarModules.Hash(definition.Modules.Modules);
				}
				foreach (var slot in definition.Slots)
				{
					hash = hash * 397 ^ GrammarPart.StableHash(slot.Symbol);
					hash = hash * 397 ^ slot.Width.GetHashCode();
					hash = hash * 397 ^ slot.Elevation.GetHashCode();
					hash = hash * 397 ^ slot.Scalable.GetHashCode();
					var rule = slot.Rule;
					if (rule != null)
					{
						hash = hash * 397 ^ GrammarPart.StableHash(rule.Grammar);
						hash = hash * 397 ^ (int)rule.Alignment;
						hash = hash * 397 ^ (int)rule.Remainder;
						hash = hash * 397 ^ (int)rule.SpawnOn;
						hash = hash * 397 ^ rule.Reverse.GetHashCode();
					}
				}
				return hash;
			}
		}

		public override void CollectExternalObjects(List<Object> result)
		{
			var definition = Data.Definition;
			if (definition == null)
			{
				return;
			}
			result.Add(definition);
			if (definition.Modules != null)
			{
				result.Add(definition.Modules);
				foreach (var module in definition.Modules.Modules)
				{
					if (module.Prefab != null)
					{
						result.Add(module.Prefab);
					}
				}
			}
			foreach (var slot in definition.Slots)
			{
				if (slot.Rule != null)
				{
					result.Add(slot.Rule);
				}
			}
		}

		protected override async UniTask DoComputeAsync(CancellationToken ct)
		{
			NodeInfo = null;
			var definition = GetInputValue(nameof(Data.Definition), Data.Definition);
			int limit = GetInputValue(nameof(Data.MaxModules), Data.MaxModules);
			int seed = GetInputValue(nameof(Data.Seed), Data.Seed);
			string widthKey = Data.WidthAttribute;
			var sources = GetInputValues(nameof(Data.Segments), Data.Segments);
			using var slots = Slots.RentLease(0);
			using var results = Results.RentLease(0);
			using var incomplete = Incomplete.RentLease(0);
			var footprint = new RegionSet();
			GrammarSectionProgram plan = null;
			try
			{
				plan = new GrammarSectionProgram(definition, limit);
			}
			catch (System.ArgumentException error)
			{
				NodeInfo = error.Message;
			}

			var rows = new List<(PcgPointCloud Source, int Row)>();
			using var scope = OperationScope.Start(this);
			foreach (var source in sources)
			{
				if (source == null)
				{
					continue;
				}
				for (int i = 0; i < source.Count; i++)
				{
					rows.Add((source, i));
					if (scope.ShouldYield(ct: ct))
					{
						await scope.YieldAsync(ct);
					}
				}
			}

			var layouts = new GrammarSectionLayout[rows.Count];
			if (plan != null)
			{
				await PcgWorkerScheduler.RunIndexedWithProgressAsync(this, layouts.Length, i =>
				{
					var (source, row) = rows[i];
					layouts[i] = plan.Fit(source, row, widthKey, seed, ct);
				}, ct);
			}
			string firstError = null;
			await PcgWorkerScheduler.RunWithProgressAsync(this, () =>
			{
				for (int i = 0; i < layouts.Length; i++)
				{
					ct.ThrowIfCancellationRequested();
					var (source, row) = rows[i];
					var layout = layouts[i];
					if (layout == null || layout.Incomplete)
					{
						incomplete.Value.AppendFrom(source, row);
					}
					if (layout != null)
					{
						firstError ??= layout.Error;
						layout.WriteTo(plan, source, row, slots.Value, results.Value, footprint, ct);
					}
				}
			}, ct);
			ct.ThrowIfCancellationRequested();
			results.Publish();
			slots.Publish();
			incomplete.Publish();
			Modules.Value = definition == null ? null : definition.Modules;
			Footprint.Value = footprint;
			NodeInfo ??= firstError ?? $"Slots {Slots.Value.Count} · Modules {Results.Value.Count} · Incomplete {Incomplete.Value.Count}";
		}

		public override void DrawPreview(Transform transform)
		{
			GizmosUtility.DrawPoints(this, ShowResults ? Results.Value : Incomplete.Value, GetGizmosOptions(), transform);
			if (ShowResults)
			{
				GizmosUtility.DrawPoints(this, Slots.Value, GetGizmosOptions(), transform);
			}
		}
	}
}

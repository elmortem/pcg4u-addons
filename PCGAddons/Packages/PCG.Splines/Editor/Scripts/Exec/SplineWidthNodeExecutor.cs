using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using PCG.Attributes;
using PCG.Collections;
using PCG.Exec;
using PCG.GraphModel;
using PCG.Splines.Tools;
using PCG.Splines.Utilities;
using PCG.Utilities;
using Unity.Mathematics;
using UnityEngine;

namespace PCG.Splines
{
	public sealed class SplineWidthNodeExecutor : PcgAsyncPreviewNodeExecutor<SplineWidthNode>, IShowResults, INodeInfo
	{
		public PcgOutput<PcgSplineSet> Results;
		public PcgOutput<PcgSplineSet> Unmatched;

		private SplineWidthPreview _preview;
		private int _matchedCount;
		private int _unmatchedCount;
		public int PreviewRow { get; set; }
		public bool ShowResults { get; set; } = true;
		public int PreviewCount => ShowResults ? _matchedCount : _unmatchedCount;
		public override bool CanCache => false;
		public override bool IsEmpty => Results.Collection == null;
		public bool HasNodeInfo => !IsEmpty;
		public string NodeInfo => $"{_matchedCount} splines, {_unmatchedCount} unmatched";

		protected override async UniTask DoComputeAsync(CancellationToken ct)
		{
			ct.ThrowIfCancellationRequested();
			var input = GetInputElements<PcgSplineSet>(nameof(Data.Splines));
			IReadOnlyList<PcgElement> elements = input.State == PcgInputState.Unconnected
				? new[] { PcgElement.Create(Data.Splines) } : input.Elements;
			var mode = Data.Mode;
			var missing = Data.Missing;
			bool constant = mode == SplineWidthMode.Constant;
			string address = Address.ToKey();
			var selector = GetInputValue(nameof(Data.Selector), Data.Selector);
			var key = GetInputValue(nameof(Data.Key), Data.Key);
			var widthName = GetInputValue(nameof(Data.WidthColumn), Data.WidthColumn);
			var fallback = GetInputValue(nameof(Data.Width), Data.Width);
			if (constant)
			{
				fallback = math.max(0.01f, fallback);
			}
			if ((constant || mode == SplineWidthMode.Table && missing == SplineMissingWidth.UseWidth)
				&& (!math.isfinite(fallback) || fallback <= 0))
			{
				throw new ArgumentException($"{address} Width must be finite and positive.");
			}
			PcgAttributeSet table = null;
			if (mode == SplineWidthMode.Table)
			{
				var tables = GetInputElements<PcgAttributeSet>(nameof(Data.Table));
				table = tables.State == PcgInputState.Unconnected ? Data.Table
					: tables.Count == 1 ? (PcgAttributeSet)tables.Elements[0].Data : null;
				if (table == null)
				{
					throw new ArgumentException($"{address} Table requires exactly one table.");
				}
			}

			using var scope = OperationScope.Start(this);
			var rows = new PcgAttributeSet[elements.Count];
			for (int i = 0; i < elements.Count; i++)
			{
				var set = (PcgSplineSet)elements[i].Data;
				if (!set.IsValid())
				{
					throw new ArgumentException($"{address} Splines element {i}, row {math.min(set.Count, set.Attributes.Count)}. Invalid attribute count.");
				}
				rows[i] = set.Attributes;
				await scope.Step(ct: ct);
			}
			SplineWidthPlan plan = null;
			await PcgWorkerScheduler.RunWithProgressAsync(this, () =>
			{
				plan = new SplineWidthPlan(this, address, rows, mode, table, selector, key, widthName, fallback, missing, ct);
			}, ct);
			await PcgWorkerScheduler.RunIndexedWithProgressAsync(this, plan.BlockCount, plan.Resolve, ct);

			int outputCount = constant && elements.Count > 0 ? 1 : elements.Count;
			var output = new PcgSplineSet[outputCount];
			var misses = new PcgSplineSet[outputCount];
			int count = 0;
			int omitted = 0;
			for (int i = 0; i < elements.Count; i++)
			{
				var source = (PcgSplineSet)elements[i].Data;
				int target = constant ? 0 : i;
				var result = output[target] ??= new PcgSplineSet();
				var unmatched = misses[target] ??= new PcgSplineSet();
				result.Attributes.AppendRows(source.Attributes, Array.Empty<int>());
				unmatched.Attributes.AppendRows(source.Attributes, Array.Empty<int>());
				for (int row = 0; row < source.Count; row++)
				{
					var spline = source[row];
					if (spline == null || spline.Count < 2)
					{
						if (!constant)
						{
							throw new ArgumentException($"{address} Splines element {i}, row {row}. A spline needs at least two knots.");
						}
						continue;
					}

					var copy = SplineCopyUtility.CopySpline(spline);
					SplineWidthUtility.SetConstant(copy, plan.Widths[i][row]);
					result.AppendFrom(source, row, copy);
					count++;
					if (plan.Unmatched[i][row])
					{
						unmatched.AppendFrom(source, row, SplineCopyUtility.CopySpline(copy));
						omitted++;
					}
					await scope.Step(ct: ct);
				}
			}
			ct.ThrowIfCancellationRequested();
			Results.Release();
			Unmatched.Release();
			for (int i = 0; i < outputCount; i++)
			{
				var origin = constant && elements.Count > 1 ? null : elements[i];
				PublishElement(nameof(Results), output[i], origin);
				PublishElement(nameof(Unmatched), misses[i], origin);
			}
			_matchedCount = count;
			_unmatchedCount = omitted;
			_preview = null;
		}

		public override void DrawPreview(Transform transform)
		{
			if (IsEmpty || PreviewCount == 0)
			{
				return;
			}
			int row = math.clamp(PreviewRow, 0, PreviewCount - 1);
			var matrix = Gizmos.matrix;
			var color = Gizmos.color;
			try
			{
				Gizmos.color = ShowResults ? GetGizmosOptions().Color : Color.yellow;
				foreach (var element in (ShowResults ? Results : Unmatched).Collection.Elements)
				{
					var set = (PcgSplineSet)element.Data;
					SplinesGizmoUtility.DrawGizmos(set.Splines, transform);
					if (row >= 0 && row < set.Count)
					{
						if (_preview == null || _preview.Source != set[row])
						{
							_preview = new SplineWidthPreview(set[row]);
						}
						_preview.Draw(transform);
					}
					row -= set.Count;
				}
			}
			finally
			{
				Gizmos.color = color;
				Gizmos.matrix = matrix;
			}
		}
	}
}

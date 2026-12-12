using System.Threading;
using Cysharp.Threading.Tasks;
using PCG.Exec;
using PCG.GraphModel;
using PCG.Points;
using PCG.Utilities;
using UnityEngine;

namespace PCG.Grammar.Editors
{
	public sealed class SelectGrammarNodeExecutor : PcgAsyncPreviewNodeExecutor<SelectGrammarNode>, IPointsCount, IShowResults, INodeInfo
	{
		public PcgOutput<PcgPointCloud> Results;
		public PcgOutput<PcgPointCloud> Unmatched;
		public bool ShowResults { get; set; } = true;
		public override bool IsEmpty => Results.Value == null || Unmatched.Value == null;
		public int PointsCount => (ShowResults ? Results.Value : Unmatched.Value)?.Count ?? 0;
		public bool HasNodeInfo => !IsEmpty;
		public string NodeInfo => $"Segments {Results.Value?.Count} · Unmatched {Unmatched.Value?.Count}";

		protected override async UniTask DoComputeAsync(CancellationToken ct)
		{
			var sources = GetInputValues(nameof(Data.Segments), Data.Segments);
			var criteria = Data.Criteria.ToArray();
			int fallback = GetInputValue(nameof(Data.DefaultIndex), Data.DefaultIndex);
			using var selected = Results.RentLease(0);
			using var rejected = Unmatched.RentLease(0);
			await PcgWorkerScheduler.RunWithProgressAsync(this, () =>
			{
				foreach (var cloud in sources)
				{
					if (cloud == null)
					{
						continue;
					}
					for (int row = 0; row < cloud.Count; row++)
					{
						ct.ThrowIfCancellationRequested();
						int index = fallback;
						bool matched = false;
						foreach (var criterion in criteria)
						{
							if (criterion != null && criterion.Matches(cloud, row))
							{
								index = criterion.GrammarIndex;
								matched = true;
								break;
							}
						}
						var output = selected.Value;
						output.AppendFrom(cloud, row);
						output.Attributes.Set("grammarIndex", output.Count - 1, index);
						if (!matched)
						{
							rejected.Value.AppendFrom(output, output.Count - 1);
						}
					}
				}
			}, ct);
			ct.ThrowIfCancellationRequested();
			selected.Publish();
			rejected.Publish();
		}

		public override void DrawPreview(Transform transform)
		{
			GizmosUtility.DrawPoints(this, ShowResults ? Results.Value : Unmatched.Value, GetGizmosOptions(), transform);
		}
	}
}

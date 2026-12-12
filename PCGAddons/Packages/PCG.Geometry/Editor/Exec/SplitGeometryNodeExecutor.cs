using System.Threading;
using Cysharp.Threading.Tasks;
using PCG.Exec;
using UnityEngine;

namespace PCG.Geometry
{
	public sealed class SplitGeometryNodeExecutor : PcgAsyncPreviewNodeExecutor<SplitGeometryNode>, INodeInfo, IShowResults
	{
		public PcgOutput<GeometryMesh> Geometry;
		public PcgOutput<GeometryMesh> Remainder;

		public bool ShowResults { get; set; } = true;
		public override bool IsEmpty => Geometry.Value == null || Remainder.Value == null;
		public bool HasNodeInfo => !IsEmpty && (IsComputed || IsComputing);
		public string NodeInfo => $"Positive {Geometry.Value.Count}   Negative {Remainder.Value.Count}";

		protected override async UniTask DoComputeAsync(CancellationToken ct)
		{
			var source = GetInputValue(nameof(Data.Source), Data.Source);
			var origin = GetInputValue(nameof(Data.Origin), Data.Origin);
			var normal = GetInputValue(nameof(Data.Normal), Data.Normal);
			var work = new GeometryWork(ct, () => PcgComputeSystem.ReportProgress(this));
			var pair = await PcgWorkerScheduler.RunWithProgressAsync(this,
				() => GeometrySplit.Apply(source, origin, normal, work), ct);
			Geometry.Value = pair.Positive;
			Remainder.Value = pair.Negative;
		}

		public override void DrawPreview(Transform transform)
		{
			if (!IsEmpty)
			{
				GeometryPreview.Draw(ShowResults ? Geometry.Value : Remainder.Value, GetGizmosOptions().Color);
			}
		}
	}
}

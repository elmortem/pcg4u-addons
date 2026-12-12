using System.Threading;
using Cysharp.Threading.Tasks;
using PCG.Exec;
using PCG.Sweep;
using UnityEngine;

namespace PCG.Geometry
{
	public sealed class CutProfileNodeExecutor : PcgAsyncPreviewNodeExecutor<CutProfileNode>, INodeInfo, IShowResults
	{
		public PcgOutput<GeometryMesh> Geometry;
		public PcgOutput<GeometryMesh> Removed;

		public bool ShowResults { get; set; } = true;
		public override bool IsEmpty => Geometry.Value == null || Removed.Value == null;
		public bool HasNodeInfo => !IsEmpty && (IsComputed || IsComputing);
		public string NodeInfo => $"Kept {Geometry.Value.Count}   Removed {Removed.Value.Count}";

		protected override async UniTask DoComputeAsync(CancellationToken ct)
		{
			var source = GetInputValue(nameof(Data.Profile), Data.Profile);
			var cutters = GetInputValues<SweepProfile>(nameof(Data.Cutters));
			float depth = GetInputValue(nameof(Data.Depth), Data.Depth);
			var work = new GeometryWork(ct, () => PcgComputeSystem.ReportProgress(this));
			var pair = await PcgWorkerScheduler.RunWithProgressAsync(this,
				() => ProfileCut.Apply(source, cutters, depth, work), ct);
			Geometry.Value = pair.Kept;
			Removed.Value = pair.Removed;
		}

		public override void DrawPreview(Transform transform)
		{
			if (!IsEmpty)
			{
				GeometryPreview.Draw(ShowResults ? Geometry.Value : Removed.Value, GetGizmosOptions().Color);
			}
		}
	}
}

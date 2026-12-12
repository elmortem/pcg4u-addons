using System.Threading;
using Cysharp.Threading.Tasks;
using PCG.Exec;
using PCG.Points;
using PCG.Utilities;
using UnityEngine;

namespace PCG.Geometry
{
	public sealed class PanelGridNodeExecutor : PcgAsyncPreviewNodeExecutor<PanelGridNode>, INodeInfo, IShowResults
	{
		public PcgOutput<GeometryMesh> Geometry;
		public PcgOutput<PcgPointCloud> Centers;

		public bool ShowResults { get; set; } = true;
		public override bool IsEmpty => Geometry.Value == null || Geometry.Value.Count == 0 || Centers.Value == null;
		public bool HasNodeInfo => !IsEmpty && (IsComputed || IsComputing);
		public string NodeInfo => $"Panels {Centers.Value.Count}   Triangles {Geometry.Value.Count}";

		protected override async UniTask DoComputeAsync(CancellationToken ct)
		{
			var source = GetInputValue(nameof(Data.Source), Data.Source);
			var right = GetInputValue(nameof(Data.Right), Data.Right);
			var size = GetInputValue(nameof(Data.CellSize), Data.CellSize);
			var origin = GetInputValue(nameof(Data.GridOrigin), Data.GridOrigin);
			float shift = GetInputValue(nameof(Data.RowShift), Data.RowShift);
			float gap = GetInputValue(nameof(Data.Gap), Data.Gap);
			float height = GetInputValue(nameof(Data.Height), Data.Height);
			var work = new GeometryWork(ct, () => PcgComputeSystem.ReportProgress(this));
			using var lease = Centers.RentLease(0);
			Geometry.Value = await PcgWorkerScheduler.RunWithProgressAsync(this,
				() => PanelGrid.Build(source, right, size, origin, shift, gap, height, lease.Value, work), ct);
			lease.Publish();
		}

		public override void DrawPreview(Transform transform)
		{
			if (IsEmpty)
			{
				return;
			}
			if (ShowResults)
			{
				GeometryPreview.Draw(Geometry.Value, GetGizmosOptions().Color);
			}
			else
			{
				GizmosUtility.DrawPoints(this, Centers.Value, GetGizmosOptions(), transform);
			}
		}
	}
}

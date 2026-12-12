using System.Threading;
using Cysharp.Threading.Tasks;
using PCG.Exec;
using UnityEngine;

namespace PCG.Geometry
{
	public sealed class SelectGeometryFacesNodeExecutor : PcgAsyncPreviewNodeExecutor<SelectGeometryFacesNode>, INodeInfo, IShowResults
	{
		public PcgOutput<GeometryMesh> Geometry;
		public PcgOutput<GeometryMesh> Remainder;

		public bool ShowResults { get; set; } = true;
		public override bool IsEmpty => Geometry.Value == null || Remainder.Value == null;
		public bool HasNodeInfo => !IsEmpty && (IsComputed || IsComputing);
		public string NodeInfo => $"Selected {Geometry.Value.Count}   Remaining {Remainder.Value.Count}";

		protected override async UniTask DoComputeAsync(CancellationToken ct)
		{
			var source = GetInputValue(nameof(Data.Source), Data.Source);
			int surface = GetInputValue(nameof(Data.Surface), Data.Surface);
			var direction = GetInputValue(nameof(Data.Direction), Data.Direction);
			float angle = GetInputValue(nameof(Data.MaxAngle), Data.MaxAngle);
			float area = GetInputValue(nameof(Data.MinArea), Data.MinArea);
			var work = new GeometryWork(ct, () => PcgComputeSystem.ReportProgress(this));
			var pair = await PcgWorkerScheduler.RunWithProgressAsync(this,
				() => FaceOperations.Select(source, surface, direction, angle, area, work), ct);
			Geometry.Value = pair.Selected;
			Remainder.Value = pair.Remainder;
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

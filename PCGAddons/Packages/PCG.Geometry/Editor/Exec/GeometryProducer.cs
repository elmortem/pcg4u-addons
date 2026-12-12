using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using PCG.Exec;
using PCG.GraphModel;
using UnityEngine;

namespace PCG.Geometry
{
	public abstract class GeometryProducer<T> : PcgAsyncPreviewNodeExecutor<T>, INodeInfo where T : PcgPreviewNode
	{
		public PcgOutput<GeometryMesh> Geometry;

		public override bool IsEmpty => Geometry.Value == null || Geometry.Value.Count == 0;
		public bool HasNodeInfo => !IsEmpty && (IsComputed || IsComputing);
		public string NodeInfo => $"Vertices {Geometry.Value.Vertices.Length}   Triangles {Geometry.Value.Count}";

		protected abstract Func<GeometryWork, GeometryMesh> Capture();

		protected override async UniTask DoComputeAsync(CancellationToken ct)
		{
			var compute = Capture();
			var work = new GeometryWork(ct, () => PcgComputeSystem.ReportProgress(this));
			Geometry.Value = await PcgWorkerScheduler.RunWithProgressAsync(this, () => compute(work), ct);
		}

		public override void DrawPreview(Transform transform)
		{
			if (!IsEmpty)
			{
				GeometryPreview.Draw(Geometry.Value, GetGizmosOptions().Color);
			}
		}
	}
}

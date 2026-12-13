using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using PCG.Exec;
using PCG.Meshes;
using PCG.Splines;
using PCG.Utilities;
using UnityEngine;

namespace PCG.Geometry
{
	public sealed class MeshAlongSplineNodeExecutor : PcgAsyncPreviewNodeExecutor<MeshAlongSplineNode>, INodeInfo
	{
		private Mesh _lastMesh;
		private int _lastVersion;
		private SegmentSource _snapshot;

		public PcgOutput<GeometryMesh> Geometry;

		public override bool IsEmpty => Geometry.Value == null || Geometry.Value.Count == 0;
		public bool HasNodeInfo => !IsEmpty && (IsComputed || IsComputing);
		public string NodeInfo => $"Vertices {Geometry.Value.Vertices.Length}   Triangles {Geometry.Value.Count}";

		private Mesh Source => GetInputPort(nameof(Data.Source)) is { IsConnected: true }
			? GetInputValue<Mesh>(nameof(Data.Source))
			: Data.Source;

		public override int GetVersionSalt()
		{
			var source = Source;
			return unchecked((PcgObjectIdentity.Get(source) * 397 ^ PcgMeshContentVersion.Get(source)) * 397 ^ 1);
		}

		public override void CollectExternalObjects(List<Object> result)
		{
			var source = Source;
			if (source != null)
			{
				result.Add(source);
			}
		}

		protected override async UniTask DoComputeAsync(CancellationToken ct)
		{
			var source = Source;
			if (source == null)
			{
				_lastMesh = null;
				_snapshot = null;
				Geometry.Value = new GeometryMesh();
				return;
			}

			var paths = new List<SplineSnapshot>();
			using (var scope = OperationScope.Start(this))
			{
				foreach (var set in GetInputValues(nameof(Data.Splines), Data.Splines))
				{
					if (set == null)
					{
						continue;
					}
					foreach (var path in set)
					{
						if (path.Count >= 2)
						{
							paths.Add(SplineSnapshot.Capture(path));
						}
						await scope.Step(ct: ct);
					}
				}
			}
			if (paths.Count == 0)
			{
				Geometry.Value = new GeometryMesh();
				return;
			}

			int version = PcgMeshContentVersion.Get(source);
			if (_lastMesh != source || _lastVersion != version || _snapshot == null)
			{
				_snapshot = SegmentSource.Capture(source);
				_lastMesh = source;
				_lastVersion = version;
			}
			var snapshot = _snapshot;
			var settings = new SegmentSettings
			{
				Forward = Data.Forward,
				Tiling = Data.Tiling,
				Seams = Data.Seams,
				UvMode = Data.UvMode,
				Scale = GetInputValue(nameof(Data.Scale), Data.Scale),
				CenterWidth = GetInputValue(nameof(Data.CenterWidth), Data.CenterWidth),
				Offset = GetInputValue(nameof(Data.Offset), Data.Offset),
				StartTrim = GetInputValue(nameof(Data.StartTrim), Data.StartTrim),
				EndTrim = GetInputValue(nameof(Data.EndTrim), Data.EndTrim),
				MaxStep = GetInputValue(nameof(Data.MaxStep), Data.MaxStep),
				Up = GetInputValue(nameof(Data.Up), Data.Up),
				Miter = GetInputValue(nameof(Data.Miter), Data.Miter),
				Roll = GetInputValue(nameof(Data.Roll), Data.Roll),
				UvScale = GetInputValue(nameof(Data.UvScale), Data.UvScale),
				UvOffset = GetInputValue(nameof(Data.UvOffset), Data.UvOffset)
			};
			settings.Sample(GetInputValue(nameof(Data.WidthByT), Data.WidthByT),
				GetInputValue(nameof(Data.HeightByT), Data.HeightByT), GetInputValue(nameof(Data.BankByT), Data.BankByT));
			var work = new GeometryWork(ct, () => PcgComputeSystem.ReportProgress(this));
			Geometry.Value = await PcgWorkerScheduler.RunWithProgressAsync(this,
				() => SegmentDeformation.Build(snapshot, paths, settings, work), ct);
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

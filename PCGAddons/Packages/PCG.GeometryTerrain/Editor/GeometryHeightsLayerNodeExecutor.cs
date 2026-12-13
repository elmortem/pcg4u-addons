using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using PCG.Exec;
using PCG.Geometry;
using PCG.GraphModel;
using PCG.Points;
using PCG.Terrain;
using PCG.Utilities;
using Unity.Mathematics;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PCG.GeometryTerrain
{
	public sealed class GeometryHeightsLayerNodeExecutor : PcgAsyncPreviewNodeExecutor<GeometryHeightsLayerNode>, INodeInfo, IPointsCount, IShowResults
	{
		public PcgOutput<PcgTerrainPatch> Layer;
		public PcgOutput<PcgPointCloud> Problems;

		private Vector3[] _lines = Array.Empty<Vector3>();
		private PcgTerrainTile Previous => GetInputValue(nameof(Data.PreviousTile), Data.PreviousTile);
		private TerrainData Source => Previous?.Surface ?? GetInputValue(nameof(Data.Terrain), Data.Terrain);
		private Mesh Mesh => Data.Source == GeometrySurfaceInput.Mesh ? GetInputValue(nameof(Data.Mesh), Data.Mesh) : null;
		private TerrainData LocalTerrain => GetInputPort(nameof(Data.PreviousTile)).IsConnected || GetInputPort(nameof(Data.Terrain)).IsConnected ? null : Data.Terrain;
		private Mesh LocalMesh => Data.Source == GeometrySurfaceInput.Mesh && !GetInputPort(nameof(Data.Mesh)).IsConnected ? Data.Mesh : null;
		public override bool CanCache => false;
		public override bool IsEmpty => Layer.Value == null && PointsCount == 0;
		public int PointsCount => Problems.TotalPointCount();
		public bool ShowResults { get; set; } = true;
		public bool HasNodeInfo => !string.IsNullOrEmpty(NodeInfo);
		public string NodeInfo { get; private set; }

		public override int GetVersionSalt()
		{
			return unchecked(TerrainInput.Version(LocalTerrain, null) * 397 ^ SurfaceSnapshot.Salt(LocalMesh, Graph.GetHostTransform()));
		}

		public override void CollectExternalObjects(List<Object> result)
		{
			TerrainInput.Collect(LocalTerrain, null, result);
			SurfaceSnapshot.Collect(LocalMesh, Graph.GetHostTransform(), result);
		}

		protected override async UniTask DoComputeAsync(CancellationToken ct)
		{
			ct.ThrowIfCancellationRequested();
			using var scope = OperationScope.Start(this);
			var previous = Previous;
			var source = Source;
			if (!Data.Enabled || source == null)
			{
				Layer.Value = null;
				Problems.Rent(0);
				_lines = Array.Empty<Vector3>();
				NodeInfo = Data.Enabled ? "Connect terrain data." : "Disabled";
				return;
			}
			if (previous != null && !previous.IsCurrent)
			{
				throw new InvalidOperationException("Recompute the previous terrain stage before reading it.");
			}
			var matrix = Graph.GetHostTransform();
			Matrix4x4 world = matrix != null ? matrix.localToWorldMatrix : Matrix4x4.identity;
			if (!float.IsFinite(world.determinant) || world.determinant == 0)
			{
				throw new ArgumentException("The host transform must be invertible.");
			}
			string unused = Data.Source == GeometrySurfaceInput.Mesh ? nameof(Data.Surface) : nameof(Data.Mesh);
			if (GetInputPort(unused).IsConnected)
			{
				throw new ArgumentException($"{Address.ToKey()} Disconnect {unused} or change Source.");
			}
			float opacity = GetInputValue(nameof(Data.Opacity), Data.Opacity);
			if (!(opacity >= 0 && opacity <= 1))
			{
				throw new ArgumentOutOfRangeException(nameof(Data.Opacity), "Opacity must be in the range 0 to 1.");
			}
			var origin = previous?.Origin ?? GetInputValue(nameof(Data.Offset), Data.Offset);
			var order = new PcgTerrainOrder(GetInputValue(nameof(Data.Stage), Data.Stage),
				GetInputValue(nameof(Data.Priority), Data.Priority), Address.ToKey());
			var size = source.size;
			int resolution = source.heightmapResolution;
			var sampling = Data.Sampling;
			var overlap = Data.Overlap;
			var range = Data.OutOfRange;
			var geometry = Data.Source == GeometrySurfaceInput.Surface ? GetInputValue(nameof(Data.Surface), Data.Surface) : null;
			var mesh = Mesh;
			int version = TerrainInput.Version(source, null);
			int meshToken = SurfaceSnapshot.Salt(mesh, matrix);
			float4x4 inverse = world.inverse;
			var snapshot = new SurfaceSnapshot(geometry, mesh, Data.Source, world);
			await scope.Step(maxSteps: 1, ct: ct);
			GeometryHeightRaster raster = null;
			await PcgWorkerScheduler.RunWithProgressAsync(this, () =>
			{
				raster = new GeometryHeightRaster(snapshot, sampling, overlap, range, origin, size, resolution, ct);
			}, ct);
			await PcgWorkerScheduler.RunIndexedWithProgressAsync(this, raster.Rows, raster.Row, ct);
			using var problems = RentElement<PcgPointCloud>(nameof(Problems));
			PcgTerrainLayerPayload payload = null;
			Vector3[] lines = null;
			await PcgWorkerScheduler.RunWithProgressAsync(this, () =>
			{
				payload = raster.Finish(order, opacity, problems.Value, inverse);
				lines = payload.Bounds.width == 0 ? Array.Empty<Vector3>() : raster.Lines();
			}, ct);
			ct.ThrowIfCancellationRequested();
			if (version != TerrainInput.Version(source, null) || meshToken != SurfaceSnapshot.Salt(Mesh, Graph.GetHostTransform())
				|| previous != null && !previous.IsCurrent)
			{
				throw new OperationCanceledException("Terrain or mesh changed during height sampling.");
			}
			Problems.Release();
			problems.Publish();
			Layer.Value = new PcgTerrainPatch(source, origin, null, payload, version);
			_lines = lines;
			NodeInfo = payload.Bounds.width == 0 ? $"Empty · {PointsCount} problems" :
				$"{raster.Minimum:G5} to {raster.Maximum:G5} m · {raster.Count} samples · {PointsCount} problems";
		}

		public override void DrawPreview(Transform transform)
		{
			var options = GetGizmosOptions();
			if (!ShowResults)
			{
				GizmosUtility.DrawPoints(Problems.Collection, options, transform);
				return;
			}
			var color = Gizmos.color;
			var matrix = Gizmos.matrix;
			try
			{
				Gizmos.matrix = Matrix4x4.identity;
				Gizmos.color = options.Color;
				Gizmos.DrawLineList(_lines);
			}
			finally
			{
				Gizmos.matrix = matrix;
				Gizmos.color = color;
			}
			GizmosUtility.DrawPoints(Problems.Collection, options, transform);
		}
	}
}

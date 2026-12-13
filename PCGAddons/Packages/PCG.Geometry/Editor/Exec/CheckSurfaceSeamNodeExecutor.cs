using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using PCG.Attributes;
using PCG.Exec;
using PCG.Points;
using PCG.Terrains;
using PCG.Utilities;
using Unity.Mathematics;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PCG.Geometry
{
	public sealed class CheckSurfaceSeamNodeExecutor : PcgAsyncPreviewNodeExecutor<CheckSurfaceSeamNode>, INodeInfo, IPointsCount, IShowResults
	{
		private const int Block = 64;
		public PcgOutput<PcgPointCloud> Passed;
		public PcgOutput<PcgPointCloud> Failed;
		public PcgOutput<PcgAttributeSet> Metrics;
		public PcgOutput<bool> Valid;
		private Vector3[] _green = Array.Empty<Vector3>();
		private Vector3[] _red = Array.Empty<Vector3>();
		internal Bounds? Worst { get; private set; }
		public override bool CanCache => false;
		public override bool IsEmpty => Metrics.Value == null;
		public bool ShowResults { get; set; } = true;
		public int PointsCount => (ShowResults ? Passed.TotalPointCount() : 0) + Failed.TotalPointCount();
		public bool HasNodeInfo => !string.IsNullOrEmpty(NodeInfo);
		public string NodeInfo { get; private set; }
		private Mesh Patch => Data.Source == GeometrySurfaceInput.Mesh ? GetInputValue(nameof(Data.Patch), Data.Patch) : null;
		private PcgTerrainSource[] _resolved = Array.Empty<PcgTerrainSource>();
		private bool ConnectedTerrain => GetInputPort(nameof(Data.Tiles)).IsConnected || GetInputPort(nameof(Data.Terrain)).IsConnected;
		private Mesh LocalPatch => Data.Source == GeometrySurfaceInput.Mesh && !GetInputPort(nameof(Data.Patch)).IsConnected ? Data.Patch : null;
		private PcgTerrainSource[] Dependencies => ConnectedTerrain ? _resolved : Data.Terrain == null ?
			Array.Empty<PcgTerrainSource>() : new[] { new PcgTerrainSource(Data.Terrain, Data.Offset) };

		private PcgTerrainSource[] Sources()
		{
			if (GetInputPort(nameof(Data.Tiles)).IsConnected)
			{
				return GetInputValues<PcgTerrainSource>(nameof(Data.Tiles));
			}
			var data = GetInputValue(nameof(Data.Terrain), Data.Terrain);
			return data == null ? Array.Empty<PcgTerrainSource>() :
				new[] { new PcgTerrainSource(data, GetInputValue(nameof(Data.Offset), Data.Offset)) };
		}

		public override int GetVersionSalt()
		{
			int hash = Version(Dependencies, LocalPatch);
			return ConnectedTerrain ? hash ^ PcgExternalInvalidation.VolatileSalt : hash;
		}

		private int Version(PcgTerrainSource[] sources, Mesh mesh)
		{
			int hash = SurfaceSnapshot.Salt(mesh, Graph.GetHostTransform());
			foreach (var tile in sources)
			{
				if (tile?.Data != null)
				{
					hash = unchecked((hash * 397 ^ tile.GetContentHash()) * 397 ^ PcgTerrainContentVersion.Get(tile.Data));
					if (tile.Data.holesTexture != null)
					{
						hash = unchecked(hash * 397 ^ (int)tile.Data.holesTexture.updateCount);
					}
				}
			}
			return hash;
		}

		public override void CollectExternalObjects(List<Object> result)
		{
			SurfaceSnapshot.Collect(LocalPatch, Graph.GetHostTransform(), result);
			foreach (var tile in Dependencies)
			{
				if (tile?.Data == null)
				{
					continue;
				}
				result.Add(tile.Data);
				if (tile.Data.holesTexture != null)
				{
					result.Add(tile.Data.holesTexture);
				}
				if (tile.Terrain != null)
				{
					result.Add(tile.Terrain);
					result.Add(tile.Terrain.transform);
					result.Add(tile.Terrain.gameObject);
				}
			}
		}

		protected override async UniTask DoComputeAsync(CancellationToken ct)
		{
			ct.ThrowIfCancellationRequested();
			using var scope = OperationScope.Start(this);
			using var passed = Passed.RentLease(0);
			using var failed = Failed.RentLease(0);
			var table = new PcgAttributeSet();
			Bounds? worst = null;
			string info;
			var green = new List<Vector3>();
			var red = new List<Vector3>();
			try
			{
				var sources = Sources();
				_resolved = ConnectedTerrain ? sources : Array.Empty<PcgTerrainSource>();
				int salt = Version(sources, Patch);
				if (sources.Length == 0)
				{
					throw new ArgumentException("No terrain coverage. Connect Tiles or set Terrain.");
				}
				var tiles = Array.ConvertAll(sources, tile => new SeamTile(tile));
				var ring = GetInputValue(nameof(Data.Ring), Data.Ring);
				float step = GetInputValue(nameof(Data.Step), Data.Step);
				float radius = GetInputValue(nameof(Data.SearchRadius), Data.SearchRadius);
				var limits = new float4(GetInputValue(nameof(Data.MaxHeightGap), Data.MaxHeightGap),
					GetInputValue(nameof(Data.MaxLateralGap), Data.MaxLateralGap),
					GetInputValue(nameof(Data.MinOverlap), Data.MinOverlap),
					GetInputValue(nameof(Data.MaxNormalAngle), Data.MaxNormalAngle));
				if (!float.IsFinite(step) || step <= 0 || !float.IsFinite(radius) || radius <= 0 ||
					!math.all(math.isfinite(limits)) || math.any(limits < 0) || limits.w > 180)
				{
					throw new ArgumentException("Use positive Step and Search Radius, nonnegative limits and an angle from 0 to 180.");
				}
				var host = Graph.GetHostTransform();
				Matrix4x4 matrix = host != null ? host.localToWorldMatrix : Matrix4x4.identity;
				if (!float.IsFinite(matrix.determinant) || matrix.determinant == 0)
				{
					throw new ArgumentException("The host transform must be invertible.");
				}
				float4x4 inverse = matrix.inverse;
				string other = Data.Source == GeometrySurfaceInput.Mesh ? nameof(Data.Surface) : nameof(Data.Patch);
				if (GetInputPort(other).IsConnected)
				{
					throw new ArgumentException($"Disconnect {other} or change Source.");
				}
				var geometry = Data.Source == GeometrySurfaceInput.Surface ? GetInputValue(nameof(Data.Surface), Data.Surface) : null;
				var snapshot = new SurfaceSnapshot(geometry, Patch, Data.Source, matrix);
				List<SeamSample> samples = null;
				GeometryMesh mesh = null;
				SurfaceHeightIndex index = null;
				await PcgWorkerScheduler.RunWithProgressAsync(this, () =>
				{
					var work = new GeometryWork(ct);
					samples = SeamRing.Build(ring, matrix, tiles, step, radius, work);
					mesh = snapshot.World(work);
					if (mesh.Count == 0)
					{
						throw new ArgumentException("The insert needs at least one triangle.");
					}
					index = new SurfaceHeightIndex(mesh, new double3(0, 1, 0), Vector3.zero, work);
				}, ct);
				foreach (var tile in tiles)
				{
					foreach (int2 key in tile.Blocks)
					{
						tile.Capture(key, ct);
						await scope.Step(maxSteps: 8, ct: ct);
					}
				}
				var results = new SeamResult[samples.Count];
				await PcgWorkerScheduler.RunIndexedWithProgressAsync(this, (samples.Count + Block - 1) / Block, block =>
				{
					var section = new SeamSection(mesh, index, tiles, radius, limits, new GeometryWork(ct));
					int end = math.min((block + 1) * Block, samples.Count);
					for (int i = block * Block; i < end; i++)
					{
						results[i] = section.Measure(samples[i]);
					}
				}, ct);
				int worstIndex = -1;
				await PcgWorkerScheduler.RunWithProgressAsync(this, () =>
				{
					int stride = math.max(1, results.Length / 4096);
					for (int i = 0; i < results.Length; i++)
					{
						ct.ThrowIfCancellationRequested();
						var s = samples[i];
						var r = results[i];
						var cloud = r.Reason == null ? passed.Value : failed.Value;
						var point = new PointData { Position = math.transform(inverse, (float3)s.Center), Scale = 1, Density = 1, Normal = math.up() };
						cloud.Add(point);
						cloud.Attributes.EnsureColumn<int>("row").Values[cloud.Count - 1] = i;
						table.AddRow();
						table.EnsureColumn<float>("distance").Values[i] = (float)s.Distance;
						table.EnsureColumn<float3>("position").Values[i] = point.Position;
						table.EnsureColumn<int>("triangle").Values[i] = r.Triangle;
						table.EnsureColumn<int>("tile").Values[i] = r.Tile;
						table.EnsureColumn<int>("cellX").Values[i] = r.Cell.x;
						table.EnsureColumn<int>("cellZ").Values[i] = r.Cell.y;
						table.EnsureColumn<float>("heightGap").Values[i] = r.HeightGap;
						table.EnsureColumn<float>("lateralGap").Values[i] = r.LateralGap;
						table.EnsureColumn<float>("overlap").Values[i] = r.Overlap;
						table.EnsureColumn<float>("normalAngle").Values[i] = r.Angle;
						table.EnsureManagedColumn<string>("reason").Values[i] = r.Reason ?? "Passed";
						bool update = r.Reason != null && (worstIndex < 0 || r.Score > results[worstIndex].Score);
						if (update)
						{
							worstIndex = i;
						}
						if (update || i % stride == 0)
						{
							var lines = r.Reason == null ? green : red;
							var delta = new double3(s.Direction.x, 0, s.Direction.y) * radius;
							lines.Add((float3)(s.Center - delta));
							lines.Add((float3)(s.Center + delta));
						}
					}
				}, ct);
				if (salt != Version(sources, Patch))
				{
					throw new OperationCanceledException("A terrain, mesh or host changed during the seam check.");
				}
				if (worstIndex >= 0)
				{
					var sample = samples[worstIndex];
					worst = new Bounds((float3)sample.Center, Vector3.one * (radius * 2));
					info = $"{failed.Value.Count} failed · {results[worstIndex].Reason} at {sample.Distance:G5} m";
				}
				else
				{
					info = $"{results.Length} passed";
				}
			}
			catch (ArgumentException error) when (table.Count == 0)
			{
				info = error.Message;
			}
			ct.ThrowIfCancellationRequested();
			passed.Publish();
			failed.Publish();
			Metrics.Value = table;
			Valid.Value = table.Count > 0 && Failed.Value.Count == 0;
			Worst = worst;
			_green = green.ToArray();
			_red = red.ToArray();
			NodeInfo = info;
		}

		public override void DrawPreview(Transform transform)
		{
			var color = Gizmos.color;
			var matrix = Gizmos.matrix;
			try
			{
				Gizmos.matrix = Matrix4x4.identity;
				if (ShowResults)
				{
					Gizmos.color = Color.green;
					Gizmos.DrawLineList(_green);
				}
				Gizmos.color = Color.red;
				Gizmos.DrawLineList(_red);
			}
			finally
			{
				Gizmos.matrix = matrix;
				Gizmos.color = color;
			}
			if (!ShowResults)
			{
				GizmosUtility.DrawPoints(Failed.Collection, GetGizmosOptions(), transform);
			}
		}
	}
}

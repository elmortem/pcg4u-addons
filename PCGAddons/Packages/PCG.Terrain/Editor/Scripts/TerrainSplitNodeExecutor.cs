using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using PCG.Collections;
using PCG.Exec;
using PCG.GraphModel;
using PCG.Terrains;
using PCG.Utilities;
using Unity.Mathematics;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PCG.Terrain
{
	public sealed class TerrainSplitNodeExecutor : PcgAsyncPreviewNodeExecutor<TerrainSplitNode>, INodeInfo
	{
		public PcgOutput<PcgTerrainSource> Tiles;
		public PcgOutput<int> Count;
		private readonly List<TerrainData> _owned = new();
		private readonly List<Bounds> _preview = new();

		private PcgTerrainTile Previous => GetInputValue(nameof(Data.PreviousTile), Data.PreviousTile);
		private TerrainData Source => Previous?.Surface ?? GetInputValue(nameof(Data.Terrain), Data.Terrain);
		private TerrainData Authored => TerrainInput.Authored(GetInputPort(nameof(Data.PreviousTile)), GetInputPort(nameof(Data.Terrain)), Data.Terrain);
		public override bool IsEmpty => _owned.Count == 0;
		public override bool CanCache => false;
		public bool HasNodeInfo => !string.IsNullOrEmpty(NodeInfo);
		public string NodeInfo { get; private set; }

		public override int GetVersionSalt()
		{
			return TerrainInput.Version(Authored, null);
		}

		public override void CollectExternalObjects(List<Object> result)
		{
			TerrainInput.Collect(Authored, null, result);
		}

		protected override async UniTask DoComputeAsync(CancellationToken ct)
		{
			Tiles.Release();
			Count.Value = 0;
			ReleaseOwned();
			var previous = Previous;
			if (previous != null && !previous.IsCurrent)
			{
				throw new InvalidOperationException("Recompute the previous terrain stage before reading it.");
			}
			var source = Source;
			if (source == null)
			{
				NodeInfo = "Connect terrain data.";
				return;
			}
			var origin = previous?.Origin ?? GetInputValue(nameof(Data.Offset), Data.Offset);
			int columns = GetInputValue(nameof(Data.Columns), Data.Columns);
			int rows = GetInputValue(nameof(Data.Rows), Data.Rows);
			int cellsX = TerrainTileCut.Cells(source.heightmapResolution - 1, columns, "Height grid");
			int cellsZ = TerrainTileCut.Cells(source.heightmapResolution - 1, rows, "Height grid");
			int texelsX = TerrainTileCut.Cells(source.alphamapResolution, columns, "Paint grid");
			int texelsZ = TerrainTileCut.Cells(source.alphamapResolution, rows, "Paint grid");
			if (texelsX != texelsZ)
			{
				throw new ArgumentException("Use the same number of columns and rows. Unity paint maps are square.");
			}
			int resolution = GetInputValue(nameof(Data.HeightResolution), Data.HeightResolution);
			if (resolution == 0)
			{
				resolution = cellsX + 1;
			}
			TerrainTileCut.CheckResolution(resolution);
			var size = new Vector3(source.size.x / columns, source.size.y, source.size.z / rows);
			var heights = source.GetHeights(0, 0, source.heightmapResolution, source.heightmapResolution);
			var holes = source.GetHoles(0, 0, source.holesResolution, source.holesResolution);
			var layers = source.terrainLayers;
			var tiles = new float[columns * rows][,];
			await PcgWorkerScheduler.RunIndexedWithProgressAsync(this, tiles.Length, i =>
			{
				ct.ThrowIfCancellationRequested();
				tiles[i] = TerrainTileCut.Heights(heights, i % columns * cellsX, i / columns * cellsZ, cellsX, cellsZ, resolution);
			}, ct);
			using var scope = OperationScope.Start(this);
			for (int i = 0; i < tiles.Length; i++)
			{
				int x = i % columns;
				int z = i / columns;
				var data = new TerrainData { hideFlags = HideFlags.HideAndDontSave, name = $"PCG Terrain Tile {x} {z}" };
				_owned.Add(data);
				TerrainProxyLifetime.Track(this, data);
				data.heightmapResolution = resolution;
				data.size = size;
				data.SetHeights(0, 0, tiles[i]);
				if (layers.Length > 0)
				{
					data.terrainLayers = layers;
					data.alphamapResolution = texelsX;
					data.SetAlphamaps(0, 0, source.GetAlphamaps(x * texelsX, z * texelsZ, texelsX, texelsZ));
				}
				CutHoles(data, holes, x * cellsX, z * cellsZ, cellsX, cellsZ);
				var corner = origin + new Vector3(x * size.x, 0, z * size.z);
				_preview.Add(new Bounds(corner + size * 0.5f, size));
				var element = PcgElement.Create(null);
				element.DataAttributes.Set("tile", 0, i);
				element.DataAttributes.Set("tileX", 0, x);
				element.DataAttributes.Set("tileZ", 0, z);
				PublishElement(nameof(Tiles), new PcgTerrainSource(data, (float3)corner), element);
				tiles[i] = null;
				await scope.Step(maxSteps: 1, ct: ct);
			}
			Count.Value = _owned.Count;
			NodeInfo = $"{columns} × {rows} · {size.x:G5} m · {resolution}²";
		}

		private static void CutHoles(TerrainData data, bool[,] source, int startX, int startZ, int cellsX, int cellsZ)
		{
			int resolution = data.holesResolution;
			var holes = new bool[resolution, resolution];
			bool any = false;
			for (int z = 0; z < resolution; z++)
			{
				int row = startZ + (int)((z + 0.5) * cellsZ / resolution);
				for (int x = 0; x < resolution; x++)
				{
					bool solid = source[row, startX + (int)((x + 0.5) * cellsX / resolution)];
					holes[z, x] = solid;
					any |= !solid;
				}
			}
			if (any)
			{
				data.SetHoles(0, 0, holes);
			}
		}

		public override void DrawPreview(Transform transform)
		{
			var color = Gizmos.color;
			var matrix = Gizmos.matrix;
			try
			{
				Gizmos.color = GetGizmosOptions().Color;
				Gizmos.matrix = Matrix4x4.identity;
				foreach (var bounds in _preview)
				{
					Gizmos.DrawWireCube(bounds.center, bounds.size);
				}
			}
			finally
			{
				Gizmos.color = color;
				Gizmos.matrix = matrix;
			}
		}

		public override void ReleaseOutputs()
		{
			base.ReleaseOutputs();
			ReleaseOwned();
		}

		private void ReleaseOwned()
		{
			foreach (var data in _owned)
			{
				TerrainProxyLifetime.Release(data);
			}
			_owned.Clear();
			_preview.Clear();
			NodeInfo = null;
		}
	}
}

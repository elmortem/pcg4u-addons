using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using PCG.Exec;
using PCG.Splines;
using PCG.Instances;
using System.Collections.Generic;
using PCG.GraphModel;
using UnityEngine;

namespace PCG.Terrain
{
	public sealed class TerrainTilesOutputNodeExecutor : PcgAsyncPreviewNodeExecutor<TerrainTilesOutputNode>, INodeInfo
	{
		public PcgOutput<int> Count;
		public PcgOutput<List<InstanceData>> ApplyOnGenerate;
		private PcgTerrainTile[] _tiles = Array.Empty<PcgTerrainTile>();
		private int _version;

		public override bool IsEmpty => _tiles.Length == 0;
		public override bool CanCache => false;
		public bool CanApply => !IsComputing && !IsEmpty;
		public bool HasNodeInfo => true;
		public string NodeInfo => IsEmpty ? "Connect terrain tiles." : $"Prepared tiles: {_tiles.Length}";

		public int Apply(CancellationToken ct = default, Action<int, int> progress = null)
		{
			if (!CanApply || Graph.ComputeEffectiveVersion(this) != _version)
			{
				throw new InvalidOperationException("Recompute the terrain tiles first.");
			}
			return PcgTerrainStackOps.ApplyTiles(_tiles, ct, progress);
		}

		protected override UniTask DoComputeAsync(CancellationToken ct)
		{
			_tiles = Array.Empty<PcgTerrainTile>();
			Count.Value = 0;
			ApplyOnGenerate.Value = null;
			ct.ThrowIfCancellationRequested();
			var tiles = GetInputValues<PcgTerrainTile>(nameof(Data.Tiles));
			if (Data.SingleOutput != null)
			{
				if (tiles.Length != 1 || tiles[0] == null || tiles[0].Output != null)
				{
					throw new ArgumentException("Single Output requires one terrain stack with an empty Height Output.");
				}
				var source = tiles[0];
				if (source.Source == Data.SingleOutput || source.Surface == Data.SingleOutput)
				{
					throw new ArgumentException("Select a separate PCG output asset.");
				}
				tiles = new[]
				{
					new PcgTerrainTile(source.Source, Data.SingleOutput, source.Surface, source.Origin, source.Heights,
						source.Splat, source.Holes, source.GetContentHash(), () => source.IsCurrent)
				};
			}
			foreach (var tile in tiles)
			{
				if (tile == null || tile.Output == null)
				{
					throw new ArgumentException("Assign a separate PCG output for each terrain stack.");
				}
			}
			_version = Graph.ComputeEffectiveVersion(this);
			_tiles = tiles;
			Count.Value = tiles.Length;
			if (tiles.Length > 0 && PcgGenerationScope.IsGeneratingFor(this))
			{
				foreach (var target in GetOutputPort(nameof(Data.ApplyOnGenerate)).GetConnections())
				{
					if (target.Owner is ResultNodeExecutor)
					{
						PcgTerrainStackOps.ApplyTiles(_tiles, ct);
						break;
					}
				}
			}
			ApplyOnGenerate.Value = new List<InstanceData>();
			return UniTask.CompletedTask;
		}

		public override void DrawPreview(Transform transform)
		{
			var color = Gizmos.color;
			var matrix = Gizmos.matrix;
			try
			{
				Gizmos.matrix = Matrix4x4.identity;
				Gizmos.color = GetGizmosOptions().Color;
				foreach (var tile in _tiles)
				{
					if (tile.Surface != null)
					{
						var size = tile.Surface.size;
						Gizmos.DrawWireCube(tile.Origin + size * 0.5f, size);
					}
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
			_tiles = Array.Empty<PcgTerrainTile>();
		}
	}
}

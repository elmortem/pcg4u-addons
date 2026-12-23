using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using PCG.Exec;
using PCG.GraphModel;
using PCG.Terrains;
using PCG.Utilities;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PCG.Terrain
{
	public sealed class TerrainCanvasNodeExecutor : PcgAsyncPreviewNodeExecutor<TerrainCanvasNode>, INodeInfo
	{
		private const int PaintRows = 256;
		public PcgOutput<TerrainData> Surface;
		public PcgOutput<Vector3> Origin;
		public PcgOutput<PcgTerrainTile> Tile;
		private TerrainData _owned;

		private PcgTerrainTile Previous => GetInputValue(nameof(Data.PreviousTile), Data.PreviousTile);
		private TerrainData Source => Previous?.Surface ?? GetInputValue(nameof(Data.Terrain), Data.Terrain);
		private TerrainData Authored => TerrainInput.Authored(GetInputPort(nameof(Data.PreviousTile)), GetInputPort(nameof(Data.Terrain)), Data.Terrain);
		public override bool IsEmpty => Surface.Value == null;
		public override bool CanCache => false;
		public bool HasNodeInfo => !string.IsNullOrEmpty(NodeInfo);
		public string NodeInfo { get; private set; }

		public override int GetVersionSalt()
		{
			int salt = TerrainInput.Version(Authored, null);
			foreach (var layer in Data.Layers)
			{
				salt = unchecked(salt * 397 ^ (layer == null ? 0 : PcgTerrainContentVersion.Get(layer)));
			}
			return salt;
		}

		public override void CollectExternalObjects(List<Object> result)
		{
			TerrainInput.Collect(Authored, null, result);
			foreach (var layer in Data.Layers)
			{
				if (layer != null)
				{
					result.Add(layer);
				}
			}
		}

		protected override async UniTask DoComputeAsync(CancellationToken ct)
		{
			ReleaseOwned();
			var previous = Previous;
			if (previous != null && !previous.IsCurrent)
			{
				throw new InvalidOperationException("Recompute the previous terrain stage before reading it.");
			}
			int resolution = GetInputValue(nameof(Data.HeightResolution), Data.HeightResolution);
			int texels = GetInputValue(nameof(Data.PaintResolution), Data.PaintResolution);
			TerrainTileCut.CheckResolution(resolution);
			if (texels < 16 || texels > 4096 || (texels & texels - 1) != 0)
			{
				throw new ArgumentException("Use a Paint Resolution that is a power of two from 16 to 4096.");
			}
			var source = Source;
			var origin = previous?.Origin ?? GetInputValue(nameof(Data.Offset), Data.Offset);
			var size = source != null ? source.size : GetInputValue(nameof(Data.Size), Data.Size);
			var heights = await Heights(source, origin, size, resolution, ct);
			var layers = Channels(source);
			int version = Graph.ComputeEffectiveVersion(this);
			var data = new TerrainData { hideFlags = HideFlags.HideAndDontSave, name = "PCG Terrain Canvas" };
			_owned = data;
			TerrainProxyLifetime.Track(this, data);
			data.heightmapResolution = resolution;
			data.size = size;
			data.SetHeights(0, 0, heights);
			data.alphamapResolution = texels;
			if (layers.Count > 0)
			{
				data.terrainLayers = layers.ToArray();
				await Paint(source, data, layers.Count, ct);
			}
			var whole = new RectInt(0, 0, resolution, resolution);
			int dirty = EditorUtility.GetDirtyCount(data);
			Surface.Value = data;
			Origin.Value = origin;
			Tile.Value = new PcgTerrainTile(data, null, data, origin, whole, new RectInt(0, 0, texels, texels), default, version,
				() => !IsComputing && _owned != null && _owned == data && Surface.Value == data && ReferenceEquals(Previous, previous)
					&& (previous == null || previous.IsCurrent) && EditorUtility.GetDirtyCount(data) == dirty && Graph.ComputeEffectiveVersion(this) == version);
			NodeInfo = $"{size.x:G5} × {size.z:G5} m · {resolution}² · paint {texels}²";
		}

		private async UniTask<float[,]> Heights(TerrainData source, Vector3 origin, Vector3 size, int resolution, CancellationToken ct)
		{
			if (!(size.x > 0 && size.y > 0 && size.z > 0) || !float.IsFinite(size.x + size.y + size.z + origin.x + origin.y + origin.z))
			{
				throw new ArgumentException("Use a positive finite Size and a finite Offset.");
			}
			if (source != null)
			{
				var samples = source.GetHeights(0, 0, source.heightmapResolution, source.heightmapResolution);
				int cells = source.heightmapResolution - 1;
				return cells + 1 == resolution
					? samples
					: await PcgWorkerScheduler.RunWithProgressAsync(this, () => TerrainTileCut.Heights(samples, 0, 0, cells, cells, resolution), ct);
			}
			float level = (GetInputValue(nameof(Data.Level), Data.Level) - origin.y) / size.y;
			if (!(level >= 0 && level <= 1))
			{
				throw new ArgumentException("Set Level between the bottom and the top of the canvas.");
			}
			var result = new float[resolution, resolution];
			for (int z = 0; z < resolution; z++)
			{
				for (int x = 0; x < resolution; x++)
				{
					result[z, x] = level;
				}
			}
			return result;
		}

		private List<TerrainLayer> Channels(TerrainData source)
		{
			var layers = new List<TerrainLayer>();
			if (source != null)
			{
				layers.AddRange(source.terrainLayers);
			}
			foreach (var layer in Data.Layers)
			{
				if (layer == null || !AssetDatabase.IsMainAsset(layer))
				{
					throw new ArgumentException("Save each Terrain Layer as a separate asset before you add it to Layers.");
				}
				if (!layers.Contains(layer))
				{
					layers.Add(layer);
				}
			}
			return layers;
		}

		private async UniTask Paint(TerrainData source, TerrainData data, int channels, CancellationToken ct)
		{
			int texels = data.alphamapResolution;
			int inherited = source != null ? source.terrainLayers.Length : 0;
			var paint = inherited > 0 ? source.GetAlphamaps(0, 0, source.alphamapResolution, source.alphamapResolution) : null;
			using var scope = OperationScope.Start(this);
			for (int start = 0; start < texels; start += PaintRows)
			{
				int rows = Math.Min(PaintRows, texels - start);
				var band = new float[rows, texels, channels];
				for (int z = 0; z < rows; z++)
				{
					for (int x = 0; x < texels; x++)
					{
						if (paint == null)
						{
							band[z, x, 0] = 1;
							continue;
						}
						Blend(paint, band, z, x, (start + z + 0.5f) / texels, (x + 0.5f) / texels, inherited);
					}
				}
				data.SetAlphamaps(0, start, band);
				await scope.Step(maxSteps: 1, ct: ct);
			}
		}

		private static void Blend(float[,,] source, float[,,] target, int row, int column, float v, float u, int channels)
		{
			int last = source.GetLength(0) - 1;
			float x = Math.Clamp(u * (last + 1) - 0.5f, 0, last);
			float z = Math.Clamp(v * (last + 1) - 0.5f, 0, last);
			int left = Math.Min((int)x, Math.Max(0, last - 1));
			int bottom = Math.Min((int)z, Math.Max(0, last - 1));
			int right = Math.Min(last, left + 1);
			int top = Math.Min(last, bottom + 1);
			x -= left;
			z -= bottom;
			for (int i = 0; i < channels; i++)
			{
				float low = source[bottom, left, i] * (1 - x) + source[bottom, right, i] * x;
				float high = source[top, left, i] * (1 - x) + source[top, right, i] * x;
				target[row, column, i] = low * (1 - z) + high * z;
			}
		}

		public override void DrawPreview(Transform transform)
		{
			if (IsEmpty)
			{
				return;
			}
			var color = Gizmos.color;
			var matrix = Gizmos.matrix;
			Gizmos.color = GetGizmosOptions().Color;
			Gizmos.matrix = Matrix4x4.identity;
			Gizmos.DrawWireCube(Origin.Value + Surface.Value.size * 0.5f, Surface.Value.size);
			Gizmos.color = color;
			Gizmos.matrix = matrix;
		}

		public override void ReleaseOutputs()
		{
			base.ReleaseOutputs();
			ReleaseOwned();
		}

		private void ReleaseOwned()
		{
			Surface.Value = null;
			Tile.Value = null;
			if (_owned != null)
			{
				TerrainProxyLifetime.Release(_owned);
				_owned = null;
			}
			NodeInfo = null;
		}
	}
}

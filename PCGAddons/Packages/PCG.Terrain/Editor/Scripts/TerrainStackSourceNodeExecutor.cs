using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using PCG.Exec;
using PCG.GraphModel;
using PCG.Utilities;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PCG.Terrain
{
	public sealed class TerrainStackSourceNodeExecutor : PcgAsyncPreviewNodeExecutor<TerrainStackSourceNode>, INodeInfo
	{
		public PcgOutput<TerrainData> Surface;
		public PcgOutput<Vector3> Offset;
		public PcgOutput<PcgTerrainTile> Tile;
		private TerrainPreview _preview;
		private TerrainData _owned;
		private TerrainData _composedSource;
		private int _previewCount;
		private PcgTerrainTile Previous => GetInputValue(nameof(Data.PreviousTile), Data.PreviousTile);
		private TerrainData Source => Previous?.Surface ?? GetInputValue(nameof(Data.Terrain), Data.Terrain);
		private TerrainData Authored => TerrainInput.Authored(GetInputPort(nameof(Data.PreviousTile)), GetInputPort(nameof(Data.Terrain)), Data.Terrain);
		public override bool IsEmpty => Surface.Value == null;
		public override bool CanCache => false;
		public bool HasNodeInfo => !string.IsNullOrEmpty(NodeInfo);
		public string NodeInfo { get; private set; }
		public bool CanApplyHeights => !IsComputing && _owned != null && Surface.Value == _owned
			&& _composedSource != null && Tile.Value?.Output != null;

		public RectInt ApplyHeights()
		{
			if (!CanApplyHeights || !Tile.Value.IsCurrent)
			{
				throw new InvalidOperationException("Set a height output and recompute the terrain preview first.");
			}
			return PcgTerrainStackOps.ApplyHeights(Tile.Value.Source, Tile.Value.Output, _owned, Tile.Value.Heights);
		}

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
			ct.ThrowIfCancellationRequested();
			_composedSource = null;
			var previous = Previous;
			if (previous != null && !previous.IsCurrent)
			{
				throw new InvalidOperationException("Recompute the previous terrain stage before reading it.");
			}
			var terrain = Source;
			if (terrain == null)
			{
				ReleaseOutputs();
				NodeInfo = "Connect terrain data.";
				return;
			}
			int version = Graph.ComputeEffectiveVersion(this);
			var heightBounds = previous?.Heights ?? default;
			var paintBounds = previous?.Splat ?? default;
			var holeBounds = previous?.Holes ?? default;
			var origin = previous?.Origin ?? GetInputValue(nameof(Data.TerrainOffset), Data.TerrainOffset);
			var patches = GetInputValues<PcgTerrainPatch>(nameof(Data.Layers));
			bool limit = GetInputValue(nameof(Data.LimitStage), Data.LimitStage);
			int before = GetInputValue(nameof(Data.BeforeStage), Data.BeforeStage);
			var composition = PcgTerrainComposition.Empty;
			var paints = new Dictionary<string, TerrainLayer>(StringComparer.Ordinal);
			var ids = new HashSet<string>(StringComparer.Ordinal);
			foreach (var patch in patches)
			{
				if (patch == null || limit && patch.Payload.Order.Stage >= before || patch.Payload.Bounds.width == 0)
				{
					continue;
				}
				if (patch.Source != terrain || !patch.Origin.Equals(origin))
				{
					throw new ArgumentException("Use the same Terrain and Offset for each patch and the stack source.");
				}
				if (!ids.Add(patch.Payload.Order.Id))
				{
					throw new ArgumentException($"Terrain layer {patch.Payload.Order.Id} is connected more than once.");
				}
				composition = composition.WriteLayer(patch.Payload);
				if (patch.Payload.Channel == PcgTerrainChannel.Height)
				{
					heightBounds = PcgTerrainStackOps.Union(heightBounds, patch.Payload.Bounds);
				}
				else if (patch.Payload.Channel == PcgTerrainChannel.Splat)
				{
					paintBounds = PcgTerrainStackOps.Union(paintBounds, patch.Payload.Bounds);
				}
				else if (patch.Payload.Channel == PcgTerrainChannel.Holes)
				{
					holeBounds = PcgTerrainStackOps.Union(holeBounds, patch.Payload.Bounds);
				}
				if (patch.Paint != null)
				{
					paints[patch.Payload.LayerGuid] = patch.Paint;
				}
			}
			var channels = new List<TerrainLayer>(terrain.terrainLayers);
			var guids = new List<string>(channels.Count);
			foreach (var layer in channels)
			{
				if (layer == null || !AssetDatabase.IsMainAsset(layer))
				{
					throw new ArgumentException("Save each Terrain Layer as a separate asset before compositing.");
				}
				guids.Add(AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(layer)));
			}
			for (int i = 0; i < composition.Count; i++)
			{
				var payload = composition[i];
				if (payload.Channel == PcgTerrainChannel.Splat && !guids.Contains(payload.LayerGuid))
				{
					channels.Add(paints[payload.LayerGuid]);
					guids.Add(payload.LayerGuid);
				}
			}
			var result = new TerrainData { hideFlags = HideFlags.HideAndDontSave };
			try
			{
				result.name = "PCG Terrain Composite";
				result.heightmapResolution = terrain.heightmapResolution;
				result.size = terrain.size;
				result.alphamapResolution = terrain.alphamapResolution;
				result.terrainLayers = channels.ToArray();
				await TerrainProxyBuilder.Compose(this, terrain, result, origin, composition, guids, ct);
				ct.ThrowIfCancellationRequested();
				var grid = PcgTerrainGrid.Create(origin.x, origin.z, result.size.x, result.size.z, result.heightmapResolution, false);
				var preview = new TerrainPreview(result, origin, grid, new RectInt(0, 0, result.heightmapResolution, result.heightmapResolution), null);
				ReleaseOwned();
				_owned = result;
				_composedSource = terrain;
				_previewCount = EditorUtility.GetDirtyCount(result);
				Surface.Value = result;
				Offset.Value = origin;
				var configuredOutput = Data.HeightOutput;
				var output = configuredOutput != null ? configuredOutput : previous?.Output;
				var root = previous?.Source ?? terrain;
				Tile.Value = new PcgTerrainTile(root, output, result, origin, heightBounds, paintBounds, holeBounds,
					version, () => !IsComputing && _owned != null && _owned == result && Surface.Value == result
						&& _composedSource == terrain && Source == terrain && Data.HeightOutput == configuredOutput
						&& ReferenceEquals(Previous, previous) && (previous == null || previous.IsCurrent)
						&& EditorUtility.GetDirtyCount(result) == _previewCount
						&& Graph.ComputeEffectiveVersion(this) == version);
				_preview = preview;
				NodeInfo = $"Layers {composition.Count} · Paint channels {guids.Count} · {result.heightmapResolution}²";
				TerrainProxyLifetime.Track(this, result);
			}
			finally
			{
				if (result != _owned)
				{
					Object.DestroyImmediate(result);
				}
			}
		}

		public override void DrawPreview(Transform transform)
		{
			if (!IsEmpty)
			{
				_preview.Draw(GetGizmosOptions().Color);
			}
		}

		public override void ReleaseOutputs()
		{
			base.ReleaseOutputs();
			if (Surface.Value == null)
			{
				ReleaseOwned();
			}
		}

		private void ReleaseOwned()
		{
			if (_owned != null)
			{
				TerrainProxyLifetime.Release(_owned);
				_owned = null;
			}
			_preview = null;
			_composedSource = null;
			NodeInfo = null;
		}
	}
}

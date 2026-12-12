using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PCG.Terrain
{
	internal sealed class PcgTerrainMapPlan
	{
		private readonly PcgTerrainHeightStackAsset _stack;
		private readonly PcgTerrainTile _tile;
		private readonly TerrainLayer[] _layers;
		private readonly Dictionary<PcgTerrainMapChunk, byte[]> _changes = new();
		private readonly bool _paletteChanged;

		public bool Changed => _paletteChanged || _changes.Count != 0;

		public PcgTerrainMapPlan(PcgTerrainHeightStackAsset stack, PcgTerrainTile tile, CancellationToken ct)
		{
			_stack = stack;
			_tile = tile;
			PcgTerrainMaps.Validate(stack);
			if (stack.Stamp.MapRevision != stack.MapRevision || !stack.Output.terrainLayers.SequenceEqual(stack.PaintLayers))
			{
				throw new InvalidOperationException("The output paint channels do not match their PCG stack.");
			}

			_layers = tile.Surface.terrainLayers;
			var original = tile.Source.terrainLayers;
			if (_layers.Any(layer => layer == null || !AssetDatabase.IsMainAsset(layer))
				|| _layers.Distinct().Count() != _layers.Length || !_layers.Take(original.Length).SequenceEqual(original))
			{
				throw new ArgumentException("Keep the source paint palette and append unique saved Terrain Layers.");
			}

			_paletteChanged = !_layers.SequenceEqual(stack.PaintLayers);
			Plan(stack.PaintChunks, tile.Splat, stack.PaintBounds, stack.AlphaResolution, _paletteChanged, ct);
			Plan(stack.HoleChunks, tile.Holes, stack.HoleBounds, stack.Output.holesResolution, false, ct);
		}

		private void Plan(PcgTerrainMapChunk[] chunks, RectInt current, RectInt previous, int resolution, bool all, CancellationToken ct)
		{
			PcgTerrainStackOps.CheckBounds(resolution, current);
			PcgTerrainStackOps.CheckBounds(resolution, previous);
			foreach (var chunk in chunks)
			{
				ct.ThrowIfCancellationRequested();
				var area = chunk.Bounds(resolution);
				if (!all && !area.Overlaps(current) && !area.Overlaps(previous))
				{
					continue;
				}
				var stored = chunk.Samples;
				if (!Equal(stored, PcgTerrainMaps.Read(_tile.Output, chunk, ct)))
				{
					throw new InvalidOperationException($"The output {chunk.Channel} was edited outside PCG.");
				}
				var samples = PcgTerrainMaps.Read(_tile.Surface, chunk, ct);
				if (!Equal(stored, samples))
				{
					_changes.Add(chunk, samples);
				}
			}
		}

		private static bool Equal(byte[] left, byte[] right)
		{
			if (left.Length != right.Length)
			{
				return false;
			}
			for (int i = 0; i < left.Length; i++)
			{
				if (left[i] != right[i])
				{
					return false;
				}
			}
			return true;
		}

		public void Collect(List<Object> changes)
		{
			changes.AddRange(_changes.Keys);
		}

		public void Commit(CancellationToken ct)
		{
			if (!Changed)
			{
				return;
			}
			_stack.MapRevision++;
			_stack.PaintLayers = _layers;
			_stack.PaintBounds = _tile.Splat;
			_stack.HoleBounds = _tile.Holes;
			EditorUtility.SetDirty(_stack);
			foreach (var pair in _changes)
			{
				pair.Key.Revision = _stack.MapRevision;
				pair.Key.Samples = pair.Value;
				EditorUtility.SetDirty(pair.Key);
			}
			PcgTerrainMaps.Write(_stack, ct);
		}
	}
}

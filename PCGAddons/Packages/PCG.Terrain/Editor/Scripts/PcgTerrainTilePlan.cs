using System;
using System.Collections.Generic;
using System.Threading;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PCG.Terrain
{
	internal sealed class PcgTerrainTilePlan
	{
		private readonly Dictionary<PcgTerrainHeightChunk, ushort[]> _heightChanges = new();
		private readonly Dictionary<int, ushort> _seams = new();
		private PcgTerrainMapPlan _maps;
		private RectInt _bounds;
		public readonly PcgTerrainHeightStackAsset Stack;
		public readonly TerrainData Preview;
		public readonly PcgTerrainTile Tile;
		public RectInt Dirty { get; private set; }
		public bool Changed => Dirty.width != 0 || _maps != null && _maps.Changed;

		public PcgTerrainTilePlan(PcgTerrainHeightStackAsset stack, TerrainData preview, RectInt bounds, PcgTerrainTile tile = null)
		{
			if (preview == null || preview == stack.Source || preview == stack.Output || EditorUtility.IsPersistent(preview)
				|| preview.heightmapResolution != stack.Resolution || !preview.size.Equals(stack.Size))
			{
				throw new ArgumentException("Use a temporary preview with the same grid as the source.");
			}
			if (stack.Stamp.Revision != stack.Revision)
			{
				throw new InvalidOperationException("The PCG height output is out of sync with its stack.");
			}
			PcgTerrainStackOps.CheckBounds(stack.Resolution, bounds);
			PcgTerrainStackOps.CheckBounds(stack.Resolution, stack.Bounds);
			Stack = stack;
			Tile = tile;
			Preview = preview;
			_bounds = bounds;
		}

		public void ResolveSeam(int x, int z, ushort current, ushort composed, ushort shared)
		{
			const int side = PcgTerrainHeightChunk.Side;
			int index = z / side * Stack.Columns + x / side;
			var area = Stack.ChunkBounds(index);
			int cell = (z - area.y) * area.width + x - area.x;
			if (current != Stack.Chunks[index].Levels[cell])
			{
				throw new InvalidOperationException("The shared edge was edited outside PCG. Create a new PCG Terrain Height Output.");
			}
			if (shared == composed)
			{
				return;
			}
			_seams[z * Stack.Resolution + x] = shared;
			_bounds = PcgTerrainStackOps.Union(_bounds, new RectInt(x, z, 1, 1));
		}

		public void Prepare(CancellationToken ct)
		{
			if (Tile != null)
			{
				_maps = new PcgTerrainMapPlan(Stack, Tile, ct);
			}
			var window = PcgTerrainStackOps.Union(_bounds, Stack.Bounds);
			if (window.width == 0)
			{
				return;
			}
			foreach (int index in PcgTerrainStackOps.ChunksIn(Stack, window))
			{
				ct.ThrowIfCancellationRequested();
				var area = Stack.ChunkBounds(index);
				var clip = PcgTerrainMath.Intersect(window, area);
				var active = PcgTerrainMath.Intersect(clip, _bounds);
				var current = Stack.Output.GetHeights(clip.x, clip.y, clip.width, clip.height);
				var next = active.width == 0 ? null : Preview.GetHeights(active.x, active.y, active.width, active.height);
				var original = active.Equals(clip) ? null : Stack.Source.GetHeights(clip.x, clip.y, clip.width, clip.height);
				var chunk = Stack.Chunks[index];
				ushort[] replacement = null;
				for (int z = clip.y; z < clip.yMax; z++)
				{
					ct.ThrowIfCancellationRequested();
					int cell = (z - area.y) * area.width + clip.x - area.x;
					for (int x = clip.x; x < clip.xMax; x++, cell++)
					{
						int row = z - clip.y;
						int column = x - clip.x;
						if (PcgTerrainMath.EncodeHeight(current[row, column], 0, 1) != chunk.Levels[cell])
						{
							throw new InvalidOperationException("The output was edited outside PCG. Create a new PCG Terrain Height Output.");
						}
						if (!_seams.TryGetValue(z * Stack.Resolution + x, out var level))
						{
							float value = active.Contains(new Vector2Int(x, z)) ? next[z - active.y, x - active.x] : original[row, column];
							level = PcgTerrainMath.EncodeHeight(value, 0, 1);
						}
						if (level == chunk.Levels[cell])
						{
							continue;
						}
						if (replacement == null)
						{
							replacement = (ushort[])chunk.Levels.Clone();
							_heightChanges.Add(chunk, replacement);
						}
						replacement[cell] = level;
						Dirty = PcgTerrainStackOps.Union(Dirty, new RectInt(x, z, 1, 1));
					}
				}
			}
		}

		public void Collect(List<Object> changed)
		{
			if (Changed)
			{
				changed.Add(Stack);
				changed.AddRange(_heightChanges.Keys);
				if (_maps != null)
				{
					_maps.Collect(changed);
				}
			}
		}

		public void Commit(CancellationToken ct)
		{
			if (_heightChanges.Count != 0)
			{
				Stack.Bounds = _bounds;
				Stack.Dirty = Dirty;
				Stack.Revision++;
				EditorUtility.SetDirty(Stack);
				foreach (var pair in _heightChanges)
				{
					pair.Key.Levels = pair.Value;
					pair.Key.Revision = Stack.Revision;
					EditorUtility.SetDirty(pair.Key);
				}
				PcgTerrainStackOps.Write(Stack, Dirty);
			}
			if (_maps != null)
			{
				_maps.Commit(ct);
			}
		}

		public void Restore()
		{
			if (Dirty.width != 0)
			{
				PcgTerrainStackOps.Write(Stack, Dirty);
			}
			if (_maps != null && _maps.Changed)
			{
				PcgTerrainMaps.Write(Stack, CancellationToken.None);
			}
		}
	}
}

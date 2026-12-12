using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using PCG.Exec;
using PCG.Utilities;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PCG.Terrain
{
	[InitializeOnLoad]
	public static class PcgTerrainStackOps
	{
		private const string Command = "Apply PCG Terrain Layers";
		private static readonly ConditionalWeakTable<TerrainData, PcgTerrainHeightRequest> Requests = new();

		static PcgTerrainStackOps()
		{
			Undo.undoRedoPerformed += OnUndoRedo;
		}

		public static RectInt ApplyHeights(TerrainData source, TerrainData output, TerrainData preview, RectInt bounds)
		{
			PcgTerrainHeightOutput.CheckEditor();
			var stack = PcgTerrainHeightOutput.Require(source, output);
			var plan = new PcgTerrainTilePlan(stack, preview, bounds);
			if (Requests.TryGetValue(preview, out var previous) && previous.Matches(stack, preview, bounds))
			{
				return default;
			}
			plan.Prepare(CancellationToken.None);
			Commit(new[] { plan }, CancellationToken.None, null);
			Requests.Remove(preview);
			Requests.Add(preview, new PcgTerrainHeightRequest(stack, preview, bounds));
			return plan.Dirty;
		}

		public static int ApplyTiles(IReadOnlyList<PcgTerrainTile> tiles, CancellationToken ct = default,
			Action<int, int> progress = null)
		{
			PcgTerrainHeightOutput.CheckEditor();
			ct.ThrowIfCancellationRequested();
			var plans = PcgTerrainSeams.Prepare(tiles, ct);
			for (int i = 0; i < plans.Count; i++)
			{
				progress?.Invoke(i, 2 * plans.Count);
				ct.ThrowIfCancellationRequested();
				plans[i].Prepare(ct);
			}
			return Commit(plans, ct, progress);
		}

		private static int Commit(IReadOnlyList<PcgTerrainTilePlan> plans, CancellationToken ct, Action<int, int> progress)
		{
			var changed = new List<Object>();
			foreach (var plan in plans)
			{
				plan.Collect(changed);
			}
			ct.ThrowIfCancellationRequested();
			if (changed.Count == 0)
			{
				return 0;
			}
			Undo.IncrementCurrentGroup();
			int group = Undo.GetCurrentGroup();
			Undo.SetCurrentGroupName(Command);
			var applied = new List<PcgTerrainTilePlan>();
			try
			{
				Undo.RegisterCompleteObjectUndo(changed.ToArray(), Command);
				for (int i = 0; i < plans.Count; i++)
				{
					progress?.Invoke(plans.Count + i, 2 * plans.Count);
					ct.ThrowIfCancellationRequested();
					if (plans[i].Changed)
					{
						applied.Add(plans[i]);
						plans[i].Commit(ct);
					}
				}
				ct.ThrowIfCancellationRequested();
				Undo.CollapseUndoOperations(group);
				return applied.Count;
			}
			catch
			{
				Undo.RevertAllDownToGroup(group);
				foreach (var plan in applied)
				{
					plan.Restore();
				}
				throw;
			}
			finally
			{
				Undo.IncrementCurrentGroup();
			}
		}

		private static void OnUndoRedo()
		{
			foreach (var stack in Resources.FindObjectsOfTypeAll<PcgTerrainHeightStackAsset>())
			{
				if (!EditorUtility.IsPersistent(stack) || stack.Stamp == null || stack.Stamp.Revision == stack.Revision && stack.Stamp.MapRevision == stack.MapRevision)
				{
					continue;
				}
				try
				{
					PcgTerrainHeightOutput.Validate(stack);
					var stamp = stack.Stamp;
					if (stamp.MapRevision != stack.MapRevision)
					{
						PcgTerrainMaps.Validate(stack);
						PcgTerrainMaps.Write(stack, CancellationToken.None);
					}
					if (stamp.Revision == stack.Revision)
					{
						continue;
					}
					RectInt dirty;
					if (stack.Revision == stamp.Revision + 1)
					{
						dirty = stack.Dirty;
					}
					else if (stack.Revision == stamp.Revision - 1)
					{
						dirty = stamp.LastWrite;
					}
					else
					{
						dirty = default;
						for (int i = 0; i < stack.Chunks.Length; i++)
						{
							if (stamp.ChunkRevisions[i] != stack.Chunks[i].Revision)
							{
								dirty = Union(dirty, stack.ChunkBounds(i));
							}
						}
					}
					CheckBounds(stack.Resolution, dirty);
					Write(stack, dirty);
				}
				catch (Exception error)
				{
					Debug.LogException(error, stack);
				}
			}
		}

		internal static void Write(PcgTerrainHeightStackAsset stack, RectInt dirty)
		{
			var data = stack.Output;
			var heights = new float[dirty.height, dirty.width];
			foreach (int index in ChunksIn(stack, dirty))
			{
				var chunk = stack.Chunks[index];
				var area = stack.ChunkBounds(index);
				var clip = PcgTerrainMath.Intersect(dirty, area);
				for (int z = clip.y; z < clip.yMax; z++)
				{
					int cell = (z - area.y) * area.width + clip.x - area.x;
					for (int x = clip.x; x < clip.xMax; x++, cell++)
					{
						heights[z - dirty.y, x - dirty.x] = chunk.Levels[cell] / (float)PcgTerrainMath.MaxLevel;
					}
				}
			}
			data.SetHeightsDelayLOD(dirty.x, dirty.y, heights);
			data.SyncHeightmap();
			EditorUtility.SetDirty(data);
			var stamp = stack.Stamp;
			stamp.Revision = stack.Revision;
			stamp.LastWrite = stack.Dirty;
			for (int i = 0; i < stack.Chunks.Length; i++)
			{
				stamp.ChunkRevisions[i] = stack.Chunks[i].Revision;
			}
			EditorUtility.SetDirty(stamp);
			GeometryCache.InvalidateTerrain(data);
			PcgExternalInvalidation.MarkDirty(data);
		}

		internal static IEnumerable<int> ChunksIn(PcgTerrainHeightStackAsset stack, RectInt window)
		{
			const int side = PcgTerrainHeightChunk.Side;
			int columns = stack.Columns;
			for (int z = window.y / side; z <= (window.yMax - 1) / side; z++)
			{
				for (int x = window.x / side; x <= (window.xMax - 1) / side; x++)
				{
					yield return z * columns + x;
				}
			}
		}

		internal static void CheckBounds(int resolution, RectInt bounds)
		{
			if (bounds.x < 0 || bounds.y < 0 || bounds.width < 0 || bounds.height < 0
				|| (bounds.width == 0) != (bounds.height == 0) || (long)bounds.x + bounds.width > resolution
				|| (long)bounds.y + bounds.height > resolution)
			{
				throw new ArgumentOutOfRangeException(nameof(bounds), "Keep the sample rectangle inside the terrain grid.");
			}
		}

		internal static RectInt Union(RectInt a, RectInt b)
		{
			if (a.width == 0)
			{
				return b;
			}
			if (b.width == 0)
			{
				return a;
			}
			int x = Math.Min(a.x, b.x);
			int z = Math.Min(a.y, b.y);
			return new RectInt(x, z, Math.Max(a.xMax, b.xMax) - x, Math.Max(a.yMax, b.yMax) - z);
		}
	}
}

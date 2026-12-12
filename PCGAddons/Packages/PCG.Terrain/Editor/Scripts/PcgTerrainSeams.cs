using System;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;

namespace PCG.Terrain
{
	internal static class PcgTerrainSeams
	{
		public static List<PcgTerrainTilePlan> Prepare(IReadOnlyList<PcgTerrainTile> tiles, CancellationToken ct)
		{
			if (tiles == null || tiles.Count == 0)
			{
				throw new ArgumentException("Connect at least one Terrain Stack Source tile.");
			}

			var outputs = new HashSet<TerrainData>();
			var ordered = new List<PcgTerrainTilePlan>(tiles.Count);
			foreach (var tile in tiles)
			{
				ct.ThrowIfCancellationRequested();
				if (tile == null || tile.Output == null || !tile.IsCurrent)
				{
					throw new InvalidOperationException("Set separate PCG outputs and recompute every connected terrain stack.");
				}
				if (!outputs.Add(tile.Output))
				{
					throw new ArgumentException("A terrain output can only be used by one tile.");
				}
				var stack = PcgTerrainHeightOutput.Require(tile.Source, tile.Output);
				ordered.Add(new PcgTerrainTilePlan(stack, tile.Surface, tile.Heights, tile));
			}
			ordered.Sort((a, b) =>
			{
				int compare = a.Tile.Origin.x.CompareTo(b.Tile.Origin.x);
				return compare == 0 ? a.Tile.Origin.z.CompareTo(b.Tile.Origin.z) : compare;
			});

			var first = ordered[0];
			var origin = first.Tile.Origin;
			var size = first.Stack.Size;
			int side = first.Stack.Resolution - 1;
			var grid = PcgTerrainGrid.Create(origin.x, origin.z, size.x, size.z, 2, false);
			var addresses = new Dictionary<Vector2Int, PcgTerrainTilePlan>();
			foreach (var plan in ordered)
			{
				var tile = plan.Tile;
				var address = grid.Offset(tile.Origin.x, tile.Origin.z);
				if (!float.IsFinite(tile.Origin.y) || tile.Origin.y != origin.y || !plan.Stack.Size.Equals(size)
					|| plan.Stack.Resolution != first.Stack.Resolution
					|| tile.Source.alphamapResolution != first.Tile.Source.alphamapResolution
					|| tile.Surface.alphamapResolution != tile.Source.alphamapResolution
					|| tile.Output.alphamapResolution != tile.Source.alphamapResolution)
				{
					throw new ArgumentException("All tiles must share their vertical origin, world size and sample resolutions.");
				}
				if (!addresses.TryAdd(address, plan))
				{
					throw new ArgumentException($"Two tiles overlap at {address}.");
				}
			}

			if (ordered.Count > 1)
			{
				Stitch(ordered, addresses, grid, side, ct);
			}
			return ordered;
		}

		private static void Stitch(List<PcgTerrainTilePlan> plans, Dictionary<Vector2Int, PcgTerrainTilePlan> addresses,
			PcgTerrainGrid grid, int side, CancellationToken ct)
		{
			var shared = new Dictionary<(long x, long z), (ushort level, bool changed)>();
			for (int pass = 0; pass < 2; pass++)
			{
				foreach (var plan in plans)
				{
					ct.ThrowIfCancellationRequested();
					var tile = plan.Tile;
					var address = grid.Offset(tile.Origin.x, tile.Origin.z);
					Edge(-1, 0);
					Edge(1, 0);
					Edge(0, -1);
					Edge(0, 1);
					Corner(-1, -1);
					Corner(-1, 1);
					Corner(1, -1);
					Corner(1, 1);

					void Edge(int dx, int dz)
					{
						if (addresses.ContainsKey(address + new Vector2Int(dx, dz)))
						{
							Visit(dx > 0 ? side : 0, dz > 0 ? side : 0, dx == 0 ? side + 1 : 1, dz == 0 ? side + 1 : 1);
						}
					}

					void Corner(int dx, int dz)
					{
						if (addresses.ContainsKey(address + new Vector2Int(dx, dz))
							&& !addresses.ContainsKey(address + new Vector2Int(dx, 0))
							&& !addresses.ContainsKey(address + new Vector2Int(0, dz)))
						{
							Visit(dx > 0 ? side : 0, dz > 0 ? side : 0, 1, 1);
						}
					}

					void Visit(int x, int z, int width, int height)
					{
						var composed = tile.Surface.GetHeights(x, z, width, height);
						var reference = (pass == 0 ? tile.Source : tile.Output).GetHeights(x, z, width, height);
						for (int row = 0; row < height; row++)
						{
							for (int column = 0; column < width; column++)
							{
								int u = x + column;
								int v = z + row;
								var key = ((long)address.x * side + u, (long)address.y * side + v);
								ushort level = PcgTerrainMath.EncodeHeight(composed[row, column], 0, 1);
								ushort other = PcgTerrainMath.EncodeHeight(reference[row, column], 0, 1);
								if (pass == 1)
								{
									plan.ResolveSeam(u, v, other, level, shared[key].level);
									continue;
								}
								bool changed = level != other;
								if (!shared.TryGetValue(key, out var previous) || changed && !previous.changed)
								{
									shared[key] = (level, changed);
								}
							}
						}
					}
				}
			}
		}
	}
}

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.TerrainUtils;
using static PCG.Terrain.Spike.TerrainStrokeEmulator;

namespace PCG.Terrain.Spike
{
	public static class SpikeTiles
	{
		public static async Task<string> RunAsync()
		{
			var report = new TerrainSpikeReport();
			report.Section("6. Tile seam");
			var rows = new List<string[]>();
			var signals = new TerrainSpikeReport();
			foreach (bool auto in new[] { false, true })
			{
				using var stand = new TerrainSpikeStand();
				var a = stand.CreateWithAlphamaps(513, 512, 2);
				var b = stand.Create(513, a.terrainData.size, new Vector3(512, 0, 0));
				var left = a.terrainData;
				var right = b.terrainData;
				right.alphamapResolution = left.alphamapResolution;
				right.terrainLayers = left.terrainLayers;
				string mode = auto ? "Auto" : "SetNeighbors";
				if (auto)
				{
					a.allowAutoConnect = b.allowAutoConnect = true;
					UnityEngine.Terrain.SetConnectivityDirty();
					await TerrainSpikeReport.Tick();
					await TerrainSpikeReport.Tick();
				}
				else
				{
					a.SetNeighbors(null, null, b, null);
					b.SetNeighbors(a, null, null, null);
				}
				var map = TerrainMap.CreateFromPlacement(a);
				bool found = map != null && map.terrainTiles.Values.Contains(a) && map.terrainTiles.Values.Contains(b);
				bool connected = a.rightNeighbor == b && b.leftNeighbor == a;
				using var log = new TerrainCallbackLog();
				log.Attach(a);
				log.Attach(b);
				var uv = new Vector2(511f / 512, 0.5f);
				RaiseLower(a, uv, 18, 1);
				ApplyDelayed();
				var edgeA = left.GetHeights(512, 0, 1, 513);
				var edgeB = right.GetHeights(0, 0, 1, 513);
				var splatA = left.GetAlphamaps(496, 256, 16, 1);
				var splatB = right.GetAlphamaps(0, 256, 16, 1);
				var holesA = left.GetHoles(496, 256, 16, 1);
				var holesB = right.GetHoles(0, 256, 16, 1);
				PaintTexture(a, uv, 7, left.terrainLayers[1]);
				ApplyDelayed();
				PaintHoles(a, uv, 7);
				ApplyDelayed();
				rows.Add(new[] { mode, found.ToString(), connected.ToString(), Same(edgeA, edgeB).ToString(),
					TerrainSpikeReport.F(edgeA[256, 0]), TerrainSpikeReport.F(edgeB[256, 0]),
					Splat(left, 496, splatA), Splat(right, 0, splatB), Holes(left, 496, holesA), Holes(right, 0, holesB) });
				signals.Line($"### {mode}\n");
				signals.Line(log.ToMarkdown());
			}
			report.Line("Brush center (511,256), width 7 m for texture and holes. Changed X indices on row 256.\n");
			report.Table(new[] { "Mode", "Both in map", "Linked", "Equal bits", "A center", "B center", "Splat A", "Splat B", "Holes A", "Holes B" }, rows);
			report.Line(signals.ToString());
			return report.ToString();
		}

		private static string Splat(TerrainData data, int x, float[,,] before)
		{
			var after = data.GetAlphamaps(x, 256, 16, 1);
			return string.Join(", ", Enumerable.Range(0, 16).Where(i => before[0, i, 1] != after[0, i, 1]).Select(i => i + x));
		}

		private static string Holes(TerrainData data, int x, bool[,] before)
		{
			var after = data.GetHoles(x, 256, 16, 1);
			return string.Join(", ", Enumerable.Range(0, 16).Where(i => before[0, i] != after[0, i]).Select(i => i + x));
		}
	}
}

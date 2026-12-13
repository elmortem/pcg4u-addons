using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using static PCG.Terrain.Spike.TerrainStrokeEmulator;

namespace PCG.Terrain.Spike
{
	public static class SpikeCallbacks
	{
		public static async Task<string> RunAsync()
		{
			using var stand = new TerrainSpikeStand();
			var terrain = stand.CreateWithAlphamaps(513, 512, 2, true);
			var data = terrain.terrainData;
			stand.PrepareVegetation(data, 128);
			using var log = new TerrainCallbackLog();
			log.Attach(terrain);
			var report = new TerrainSpikeReport();
			report.Section("1. Terrain signals");
			var rows = new List<string[]>();
			var traces = new TerrainSpikeReport();
			var rect = new RectInt(32, 32, 33, 33);
			var patch = Patch(33, 0.25f);
			var splat = new float[33, 33, 2];
			for (int y = 0; y < 33; y++)
			{
				for (int x = 0; x < 33; x++)
				{
					splat[y, x, 1] = 1;
				}
			}
			await Settle();
			await Capture("SetHeights", () => data.SetHeights(32, 32, patch));
			await Capture("SetHeightsDelayLOD", () => data.SetHeightsDelayLOD(32, 32, Patch(33, 0.3f)));
			await Capture("SyncHeightmap", data.SyncHeightmap);
			await Capture("WriteGpu(None)", () => WriteGpu(terrain, patch, rect, TerrainHeightmapSyncControl.None));
			await Capture("WriteGpu(HeightAndLod)", () => WriteGpu(terrain, Patch(33, 0.2f), rect, TerrainHeightmapSyncControl.HeightAndLod));
			await Capture("DirtyHeightmapRegion(None)", () => data.DirtyHeightmapRegion(rect, TerrainHeightmapSyncControl.None));
			await Capture("DirtyHeightmapRegion(HeightAndLod)", () => data.DirtyHeightmapRegion(rect, TerrainHeightmapSyncControl.HeightAndLod));
			var before = data.GetHeights(240, 240, 33, 33);
			await Capture("RaiseLower", () => RaiseLower(terrain, Center, 32, 1));
			bool signaled = log.Entries.Any(e => e.Kind == "heightmap");
			await Capture("ApplyDelayed(height)", ApplyDelayed);
			bool changed = !Same(before, data.GetHeights(240, 240, 33, 33));
			report.Line($"Smoke test, drawInstanced={terrain.drawInstanced}, height changed={changed}, heightmapChanged={signaled}.");
			report.Line("");
			await Capture("SetAlphamaps", () => data.SetAlphamaps(32, 32, splat));
			await Capture("PaintTexture", () => PaintTexture(terrain, Center, 32, data.terrainLayers[1]));
			await Capture("ApplyDelayed(texture)", ApplyDelayed);
			await Capture("DirtyTextureRegion(alpha,true)", () => data.DirtyTextureRegion(TerrainData.AlphamapTextureName, rect, true));
			await Capture("DirtyTextureRegion(alpha,false)", () => data.DirtyTextureRegion(TerrainData.AlphamapTextureName, rect, false));
			await Capture("SetHoles", () => data.SetHoles(32, 32, new bool[33, 33]));
			await Capture("PaintHoles", () => PaintHoles(terrain, Center, 32));
			await Capture("ApplyDelayed(holes)", ApplyDelayed);
			await Capture("DirtyTextureRegion(holes,true)", () => data.DirtyTextureRegion(TerrainData.HolesTextureName, rect, true));
			await Capture("DirtyTextureRegion(holes,false)", () => data.DirtyTextureRegion(TerrainData.HolesTextureName, rect, false));
			await Capture("SetDetailLayer", () => data.SetDetailLayer(0, 0, 0, new[,] { { 1 } }));
			await Capture("SetTreeInstances", () => data.SetTreeInstances(TerrainSpikeStand.Trees(4), true));
			await Capture("Flatten / Import Raw", () =>
			{
				Undo.RegisterCompleteObjectUndo(data, "Spike Flatten");
				data.SetHeights(0, 0, Patch(513, 0.125f));
			});
			await History("CPU", () =>
			{
				Undo.RegisterCompleteObjectUndo(data, "Spike patch");
				data.SetHeights(32, 32, patch);
			});
			await History("Brush", () =>
			{
				RaiseLower(terrain, Center, 32, 1);
				ApplyDelayed();
			});
			var proxy = stand.Own(new TerrainData { heightmapResolution = 65, alphamapResolution = 64, terrainLayers = stand.Layers(2) });
			log.Watch(proxy);
			await Capture("Proxy SetAlphamaps", () => proxy.SetAlphamaps(0, 0, splat));
			var a = proxy.GetAlphamaps(0, 0, 33, 33);
			report.Line($"Proxy layer 1={TerrainSpikeReport.F(a[0, 0, 1])}, height={TerrainSpikeReport.F(proxy.GetHeights(0, 0, 1, 1)[0, 0])}.");
			report.Line("");
			report.Table(new[] { "Write", "heightmapChanged", "textureChanged", "undoRedoEvent", "OnTerrainChanged", "ObjectChangeEvents" }, rows);
			report.Line(traces.ToString());
			return report.ToString();

			async Task Settle()
			{
				await TerrainSpikeReport.Tick();
				await TerrainSpikeReport.Tick();
			}

			async Task Capture(string name, Action action)
			{
				log.Clear();
				action();
				await Settle();
				rows.Add(new[] { name, log.Describe("heightmap"), log.Describe("texture"),
					log.Describe("undoRedo"), log.Describe("onTerrainChanged"), log.Describe("objectChange") });
				if (log.Entries.Count > 0)
				{
					traces.Line($"### {name}\n");
					traces.Line(log.ToMarkdown());
				}
			}

			async Task History(string name, Action action)
			{
				var group = new TerrainSpikeHistory(stand, "Spike " + name);
				action();
				await Capture("Undo " + name, () => group.UndoStroke());
				await Capture("Redo " + name, Undo.PerformRedo);
			}
		}
	}
}

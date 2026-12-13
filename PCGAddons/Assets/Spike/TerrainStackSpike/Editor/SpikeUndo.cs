using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using static PCG.Terrain.Spike.TerrainStrokeEmulator;

namespace PCG.Terrain.Spike
{
	public static class SpikeUndo
	{
		public static async Task<string> RunAsync()
		{
			var report = new TerrainSpikeReport();
			report.Section("4. Undo");
			var rows = new List<string[]>();
			foreach (int size in new[] { 1025, 2049, 4097 })
			{
				Measure(size, false);
			}
			Measure(4097, true);
			report.Table(new[] { "Height", "Alpha textures", "Register (ms)", "Patch restored", "Console / exception" }, rows);
			using var stand = new TerrainSpikeStand();
			var terrain = stand.Create(513, new Vector3(512, 600, 512), Vector3.zero);
			var data = terrain.terrainData;
			WriteGpu(terrain, Patch(33, 0.5f), new RectInt(0, 0, 33, 33), TerrainHeightmapSyncControl.None);
			var group = new TerrainSpikeHistory(stand, "Unrelated spike");
			var go = new GameObject("Temporary spike");
			Undo.RegisterCreatedObjectUndo(go, "Probe unrelated undo");
			group.UndoStroke();
			data.SyncHeightmap();
			report.Line($"GPU (None) after unrelated undo and sync, expected 0.5, got {TerrainSpikeReport.F(data.GetHeights(0, 0, 1, 1)[0, 0])}.\n");
			var asset = stand.Own(ScriptableObject.CreateInstance<TerrainSpikeChunk>());
			AssetDatabase.CreateAsset(asset, stand.NewAssetPath());
			var chunk = stand.Own(ScriptableObject.CreateInstance<TerrainSpikeChunk>());
			chunk.name = "Terrain Spike Subasset";
			AssetDatabase.AddObjectToAsset(chunk, asset);
			AssetDatabase.SaveAssetIfDirty(asset);
			using var log = new TerrainCallbackLog();
			log.Watch(chunk);
			var tracked = new TerrainSpikeHistory(stand, "Spike subasset");
			Undo.RegisterCompleteObjectUndo(chunk, "Edit chunk version");
			chunk.Version = 1;
			EditorUtility.SetDirty(chunk);
			await TerrainSpikeReport.Tick();
			await TerrainSpikeReport.Tick();
			log.Clear();
			tracked.UndoStroke();
			await TerrainSpikeReport.Tick();
			await TerrainSpikeReport.Tick();
			report.Line($"Subasset version after undo = {chunk.Version}.\n");
			report.Line(log.ToMarkdown());
			return report.ToString();

			void Measure(int size, bool splats)
			{
				using var probe = new TerrainSpikeStand();
				using var console = new TerrainSpikeConsole();
				var source = splats ? probe.CreateWithAlphamaps(size, 4096, 16, true)
					: probe.Create(size, new Vector3(512, 600, 512), Vector3.zero, true);
				var target = source.terrainData;
				var before = target.GetHeights(0, 0, 33, 33);
				var marker = new TerrainSpikeHistory(probe, "Spike snapshot");
				var timer = new Stopwatch();
				bool restored = false;
				string messages = console.Capture(() =>
				{
					timer.Start();
					Undo.RegisterCompleteObjectUndo(target, "Spike snapshot");
					timer.Stop();
					target.SetHeights(0, 0, Patch(33, 0.5f));
					marker.UndoStroke();
					restored = Same(before, target.GetHeights(0, 0, 33, 33));
				});
				rows.Add(new[] { size.ToString(), target.alphamapTextureCount.ToString(),
					TerrainSpikeReport.F(timer.Elapsed.TotalMilliseconds), restored.ToString(), messages });
			}
		}
	}
}

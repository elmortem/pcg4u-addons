using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using static PCG.Terrain.Spike.TerrainStrokeEmulator;

namespace PCG.Terrain.Spike
{
	public static class SpikeLock
	{
		public static async Task<string> RunAsync()
		{
			using var stand = new TerrainSpikeStand();
			using var console = new TerrainSpikeConsole();
			var terrain = stand.Create(513, new Vector3(512, 600, 512), Vector3.zero);
			var data = terrain.terrainData;
			var report = new TerrainSpikeReport();
			report.Section("2. Lock and rollback");
			var rows = new List<string[]>();
			var patch = new RectInt(240, 240, 33, 33);
			data.hideFlags |= HideFlags.NotEditable;
			Measure("RaiseLower", () =>
			{
				RaiseLower(terrain, Center, 32, 1);
				ApplyDelayed();
			});
			Measure("SetHeights", () => data.SetHeights(240, 240, Patch(33, 0.25f)));
			Measure("WriteGpu", () => WriteGpu(terrain, Patch(33, 0.3f), patch, TerrainHeightmapSyncControl.HeightAndLod));
			report.Table(new[] { "NotEditable", "Height changed", "Console / exception" }, rows);
			var path = stand.NewAssetPath();
			AssetDatabase.CreateAsset(data, path);
			report.Line($"LoadAssetAtPath flags = {AssetDatabase.LoadAssetAtPath<TerrainData>(path).hideFlags}.\n");
			data.hideFlags &= ~HideFlags.NotEditable;
			rows.Clear();
			await Rollback(false);
			await Rollback(true);
			report.Table(new[] { "History", "Group before", "Region", "Stroke changed", "Rollback exact", "After undo exact", "Group after", "Error" }, rows);
			return report.ToString();

			void Measure(string name, Action action)
			{
				var initial = data.GetHeights(240, 240, 33, 33);
				string message = console.Capture(action);
				rows.Add(new[] { name, (!Same(initial, data.GetHeights(240, 240, 33, 33))).ToString(), message });
			}

			async Task Rollback(bool revert)
			{
				var shadow = data.GetHeights(0, 0, 513, 513);
				var dirty = new RectInt();
				var history = new TerrainSpikeHistory(stand, "Rollback Spike");
				string group = $"{history.Group} {Undo.GetCurrentGroupName()}";
				TerrainCallbacks.heightmapChanged += OnHeight;
				try
				{
					RaiseLower(terrain, Center, 32, 1);
					ApplyDelayed();
					await TerrainSpikeReport.Tick();
				}
				finally
				{
					TerrainCallbacks.heightmapChanged -= OnHeight;
				}
				if (dirty.width == 0)
				{
					throw new InvalidOperationException("No height signal to roll back.");
				}
				var restored = new float[dirty.height, dirty.width];
				for (int z = 0; z < dirty.height; z++)
				{
					for (int x = 0; x < dirty.width; x++)
					{
						restored[z, x] = shadow[dirty.y + z, dirty.x + x];
					}
				}
				bool different = !Same(restored, data.GetHeights(dirty.x, dirty.y, dirty.width, dirty.height));
				WriteGpu(terrain, restored, dirty, TerrainHeightmapSyncControl.HeightAndLod);
				bool exact = Same(shadow, data.GetHeights(0, 0, 513, 513));
				string error = console.Capture(() => history.UndoStroke(revert));
				bool after = Same(shadow, data.GetHeights(0, 0, 513, 513));
				rows.Add(new[] { revert ? "RevertAllDownToGroup" : "PerformUndo", group,
					$"{dirty.x},{dirty.y} {dirty.width}x{dirty.height}", different.ToString(), exact.ToString(),
					after.ToString(), Undo.GetCurrentGroupName(), error });

				void OnHeight(UnityEngine.Terrain source, RectInt region, bool synched)
				{
					if (source != terrain)
					{
						return;
					}
					if (dirty.width == 0)
					{
						dirty = region;
						return;
					}
					dirty.SetMinMax(Vector2Int.Min(dirty.min, region.min), Vector2Int.Max(dirty.max, region.max));
				}
			}
		}
	}
}

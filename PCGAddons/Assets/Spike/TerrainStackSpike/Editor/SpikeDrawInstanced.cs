using System.Collections.Generic;
using UnityEngine;
using static PCG.Terrain.Spike.TerrainStrokeEmulator;

namespace PCG.Terrain.Spike
{
	public static class SpikeDrawInstanced
	{
		public static string Run()
		{
			using var stand = new TerrainSpikeStand();
			var terrain = stand.Create(513, new Vector3(512, 600, 512), Vector3.zero);
			var report = new TerrainSpikeReport();
			report.Section("7. drawInstanced");
			report.Line($"CreateTerrainGameObject = {terrain.drawInstanced}. Check menu-created terrain separately.\n");
			using var log = new TerrainCallbackLog();
			log.Attach(terrain);
			var rows = new List<string[]>();
			foreach (bool setting in new[] { false, true })
			{
				terrain.drawInstanced = setting;
				log.Clear();
				var time = RaiseLower(terrain, Center, 32, 1);
				int count = log.Entries.Count;
				ApplyDelayed();
				rows.Add(new[] { setting.ToString(), count.ToString(), log.Entries.Count.ToString(),
					log.Describe("heightmap"), TerrainSpikeReport.F(time) });
			}
			report.Table(new[] { "drawInstanced", "End entries", "Total entries", "heightmapChanged", "EndPaintHeightmap (ms)" }, rows);
			return report.ToString();
		}
	}
}

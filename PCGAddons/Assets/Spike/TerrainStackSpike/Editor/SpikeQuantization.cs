using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using static PCG.Terrain.Spike.TerrainStrokeEmulator;

namespace PCG.Terrain.Spike
{
	public static class SpikeQuantization
	{
		private const int Side = 129;
		private const int Top = 32766;

		public static string Run()
		{
			using var stand = new TerrainSpikeStand();
			var terrain = stand.Create(Side, new Vector3(128, 600, 128), new Vector3(0, 37.5f, 0));
			var data = terrain.terrainData;
			var origin = terrain.transform.position.y;
			var random = new System.Random(1);
			var input = new float[Side, Side];
			for (int z = 0; z < Side; z++)
			{
				for (int x = 0; x < Side; x++)
				{
					input[z, x] = random.Next(Top + 1) / (float)Top;
				}
			}
			var report = new TerrainSpikeReport();
			report.Section("3. Height quantization");
			var rows = new List<string[]>();
			foreach (int size in new[] { 600, 1000, 2000 })
			{
				data.size = new Vector3(128, size, 128);
				Measure("SetHeights", h => data.SetHeights(0, 0, h));
				Measure("DelayLOD + Sync", h =>
				{
					data.SetHeightsDelayLOD(0, 0, h);
					data.SyncHeightmap();
				});
				Measure("R16 + HeightAndLod", h => WriteGpu(terrain, h, new RectInt(0, 0, Side, Side), TerrainHeightmapSyncControl.HeightAndLod));

				void Measure(string name, Action<float[,]> write)
				{
					var h = (float[,])input.Clone();
					int first = 0;
					int errors = 0;
					int bitErrors = 0;
					float maximum = 0;
					for (int cycle = 1; cycle <= 10; cycle++)
					{
						write(h);
						var read = data.GetHeights(0, 0, Side, Side);
						errors = 0;
						bitErrors = 0;
						for (int z = 0; z < Side; z++)
						{
							for (int x = 0; x < Side; x++)
							{
								float meters = origin + read[z, x] * size;
								float quantized = Mathf.Round((meters - origin) / size * Top) / Top;
								h[z, x] = quantized;
								if (input[z, x] != quantized)
								{
									errors++;
								}
								if (BitConverter.SingleToInt32Bits(input[z, x]) != BitConverter.SingleToInt32Bits(read[z, x]))
								{
									bitErrors++;
								}
								maximum = Mathf.Max(maximum, Mathf.Abs(read[z, x] - input[z, x]) * size);
							}
						}
						if (cycle == 1)
						{
							first = errors;
						}
					}
					rows.Add(new[] { size.ToString(), name, first.ToString(), errors.ToString(), bitErrors.ToString(), TerrainSpikeReport.F(maximum) });
				}
			}
			report.Table(new[] { "Y (m)", "Write", "Δ levels #1", "Δ levels #10", "Δ float bits #10", "Max |Δ| (m)" }, rows);
			rows.Clear();
			foreach (float value in new[] { 0.49999f, 0.5f, (16383 + 0.75f) / Top, 1.0f })
			{
				data.SetHeights(0, 0, new[,] { { value } });
				var read = data.GetHeights(0, 0, 1, 1)[0, 0];
				rows.Add(new[] { value.ToString("R", CultureInfo.InvariantCulture), read.ToString("R", CultureInfo.InvariantCulture),
					TerrainSpikeReport.F(read * Top), Mathf.RoundToInt(value * Top).ToString(), Mathf.FloorToInt(value * Top).ToString() });
			}
			report.Table(new[] { "SetHeights", "GetHeights", "v × 32766", "Round", "Floor" }, rows);
			return report.ToString();
		}
	}
}

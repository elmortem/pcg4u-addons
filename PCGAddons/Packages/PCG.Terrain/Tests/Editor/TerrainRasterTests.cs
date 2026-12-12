using System;
using NUnit.Framework;
using UnityEngine;

namespace PCG.Terrain.Tests
{
	public class TerrainRasterTests
	{
		[Test]
		public void CorridorInterpolatesBothEndsAndProfile()
		{
			var grid = PcgTerrainGrid.Create(100, 200, 64, 64, 65, false);
			var path = new TerrainBrush(new Vector3(110, 10, 210), new Vector3(130, 20, 210), 2, 6);
			var raster = new TerrainRaster(grid, 65, new[] { path }, 2, 1, PcgTerrainHeightMode.Alpha, new[] { -2f, 0, 2 }, false, default);
			raster.PaintBand(0, default);
			Assert.AreEqual(16f, raster.Meters[Cell(20, 10)], 1e-5f);
			Assert.AreEqual(18f, raster.Meters[Cell(20, 14)], 1e-5f);
			Assert.AreEqual(14f, raster.Meters[Cell(20, 6)], 1e-5f);
			Assert.AreEqual(0.5f, raster.Mask[Cell(20, 15)], 1e-5f);
			Assert.AreEqual(0f, raster.Mask[Cell(20, 16)]);
			int Cell(int x, int z)
			{
				return x - raster.Window.x + (z - raster.Window.y) * raster.Window.width;
			}
		}

		[Test]
		public void OverlapUsesTheNearestCoreAndIndependentBands()
		{
			var grid = PcgTerrainGrid.Create(0, 0, 64, 64, 65, false);
			var a = new Vector3(30, 5, 30);
			var b = new Vector3(34, 9, 34);
			var brushes = new[] { new TerrainBrush(a, a, 50, 50), new TerrainBrush(b, b, 50, 50) };
			var raster = new TerrainRaster(grid, 65, brushes, 0, 0, PcgTerrainHeightMode.Alpha, Array.Empty<float>(), false, default);
			for (int band = raster.BandCount - 1; band >= 0; band--)
			{
				raster.PaintBand(band, default);
			}
			Assert.AreEqual(5f, raster.Meters[65 * 30 + 30]);
			Assert.AreEqual(9f, raster.Meters[65 * 34 + 34]);
			Assert.AreEqual(5f, raster.Meters[65 * 32 + 32]);
		}

		[Test]
		public void SlopeUsesWorldUnitsWithIndependentResolutions()
		{
			var grid = PcgTerrainGrid.Create(0, 0, 100, 80, 64, true);
			var data = new float[33, 33];
			for (int z = 0; z < 33; z++)
			{
				for (int x = 0; x < 33; x++)
				{
					data[z, x] = x / 32f;
				}
			}
			var raster = new TerrainRaster(grid, 64, Array.Empty<TerrainBrush>(), 0, 0,
				PcgTerrainHeightMode.Alpha, Array.Empty<float>(), true, default);
			var size = new Vector3(100, 100, 80);
			raster.SlopeBand(0, data, size, new Vector2(44, 46), 0, default);
			raster.SlopeBand(1, data, size, new Vector2(0, 20), 2, default);
			Assert.AreEqual(1f, raster.Mask[0]);
			Assert.AreEqual(1f, raster.Mask[2047]);
			Assert.AreEqual(0f, raster.Mask[2048]);
			Assert.AreEqual(0f, raster.Mask[4095]);
		}

		[Test]
		public void OutsideGridProducesNoPatchSamples()
		{
			var grid = PcgTerrainGrid.Create(0, 0, 100, 100, 65, false);
			var p = new Vector3(120, 50, -200);
			var raster = new TerrainRaster(grid, 65, new[] { new TerrainBrush(p, p, 3, 3) }, 1, 0,
				PcgTerrainHeightMode.Alpha, Array.Empty<float>(), false, default);
			Assert.AreEqual(0, raster.BandCount);
			Assert.IsEmpty(raster.Mask);
		}
	}
}

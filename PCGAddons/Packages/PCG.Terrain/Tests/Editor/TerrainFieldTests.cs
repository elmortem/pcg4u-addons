using System;
using System.Collections.Generic;
using NUnit.Framework;
using PCG.Noises;
using UnityEngine;

namespace PCG.Terrain.Tests
{
	public sealed class TerrainFieldTests
	{
		private static readonly Vector3 Size = new(64, 100, 64);

		private static TerrainHeights Ramp(Vector3 origin, float bottom = 0, float top = 1)
		{
			var data = new float[65, 65];
			for (int z = 0; z < 65; z++)
			{
				for (int x = 0; x < 65; x++)
				{
					data[z, x] = Mathf.Lerp(bottom, top, x / 64f);
				}
			}
			return new TerrainHeights(data, origin, Size);
		}

		private static T Defaults<T>(T field, TerrainHeights ground, NoiseData noise) where T : TerrainNoiseField
		{
			field.Ground = ground;
			field.Whole = true;
			field.Noise = noise;
			field.Wavelength = 20;
			field.WarpLength = 50;
			field.Heights = new Vector2(-1000, 1000);
			field.Degrees = new Vector2(0, 90);
			return field;
		}

		private static TerrainRaster Paint(TerrainField field, Vector3 origin, bool paint = false, IReadOnlyList<TerrainBrush> brushes = null, bool whole = true)
		{
			int resolution = paint ? 64 : 65;
			var grid = PcgTerrainGrid.Create(origin.x, origin.z, Size.x, Size.z, resolution, paint);
			var raster = new TerrainRaster(grid, resolution, brushes ?? Array.Empty<TerrainBrush>(), 0, 0,
				PcgTerrainHeightMode.Add, Array.Empty<float>(), whole, default);
			for (int band = raster.BandCount - 1; band >= 0; band--)
			{
				field.Band(raster, band, default);
			}
			return raster;
		}

		[Test]
		public void NoiseMatchesAcrossNeighbouringTiles()
		{
			var noise = new FbmNoiseData { Source = new PerlinNoiseData { Scale = 1 } };
			var next = new Vector3(Size.x, 0, 0);
			var left = Defaults(new HeightsByNoiseField { Amplitude = 30, Middle = 0.5f, Add = true }, Ramp(Vector3.zero, 0.5f, 0.5f), noise);
			var right = Defaults(new HeightsByNoiseField { Amplitude = 30, Middle = 0.5f, Add = true }, Ramp(next, 0.5f, 0.5f), noise);
			left.WarpDistance = right.WarpDistance = 12;
			var a = Paint(left, Vector3.zero);
			var b = Paint(right, next);
			float range = 0;
			for (int z = 0; z < 65; z++)
			{
				Assert.AreEqual(a.Meters[z * 65 + 64], b.Meters[z * 65], 1e-3f);
				range = Math.Max(range, Math.Abs(a.Meters[z * 65 + 64] - a.Meters[64]));
			}
			Assert.Greater(range, 1);
		}

		[Test]
		public void SharpTerracesProduceFlatSteps()
		{
			var field = Defaults(new HeightsByNoiseField { Terrace = 10, Sharpness = 1, Add = true }, Ramp(Vector3.zero), null);
			field.Validate();
			var raster = Paint(field, Vector3.zero);
			for (int x = 1; x < 64; x++)
			{
				float level = 100f * x / 64 + raster.Meters[x];
				Assert.AreEqual(Mathf.Floor(level / 10 + 0.01f) * 10, level, 0.2f);
			}
			field.Sharpness = 0;
			raster = Paint(field, Vector3.zero);
			Assert.AreEqual(0, raster.Meters[13], 1e-3f);
		}

		[Test]
		public void HeightAndSlopeLimitTheLayer()
		{
			var field = Defaults(new SplatByHeightField { Coverage = 1 }, Ramp(Vector3.zero), null);
			field.Heights = new Vector2(50, 1000);
			field.HeightFeather = 10;
			var raster = Paint(field, Vector3.zero, true);
			Assert.AreEqual(0, raster.Mask[10]);
			Assert.AreEqual(1, raster.Mask[40]);
			Assert.That(raster.Mask[29], Is.InRange(0.01f, 0.99f));
			field.Degrees = new Vector2(0, 20);
			raster = Paint(field, Vector3.zero, true);
			Assert.AreEqual(0, raster.Mask[40]);
		}

		[Test]
		public void CoverageLeavesPatches()
		{
			var field = Defaults(new SplatByHeightField { Coverage = 0.5f }, Ramp(Vector3.zero), new SimplexNoiseData { Scale = 1 });
			var raster = Paint(field, Vector3.zero, true);
			float total = 0;
			foreach (float mask in raster.Mask)
			{
				total += mask;
			}
			Assert.That(total / raster.Mask.Length, Is.InRange(0.2f, 0.8f));
		}

		[Test]
		public void StampFollowsTheProfileAndScalesWithThePoint()
		{
			var field = new TerrainStampField
			{
				Radius = 10, Reach = 2, Height = 5, ScaleHeight = true, Blend = 0.5f, Add = true, Resolution = 65,
				Profile = new[] { -1f, -1f, 1f, 1f, 1f }
			};
			field.Validate();
			var center = new Vector3(20, 3, 20);
			var large = new Vector3(48, 3, 48);
			var brushes = new[]
			{
				new TerrainBrush(center, center, field.Extent * 0.5f, field.Extent * 0.5f),
				new TerrainBrush(large, large, field.Extent, field.Extent)
			};
			field.Brushes = brushes;
			var raster = Paint(field, Vector3.zero, false, brushes, false);
			Assert.AreEqual(-2.5f, Meters(20, 20), 1e-3f);
			Assert.AreEqual(2.5f, Meters(25, 20), 1e-3f);
			Assert.AreEqual(-5, Meters(48, 48), 1e-3f);
			Assert.AreEqual(5, Meters(38, 48), 1e-3f);
			Assert.AreEqual(0, raster.Mask[(20 - raster.Window.y) * raster.Window.width + 31 - raster.Window.x]);

			float Meters(int x, int z)
			{
				return raster.Meters[(z - raster.Window.y) * raster.Window.width + x - raster.Window.x];
			}
		}
	}
}

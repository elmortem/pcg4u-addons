using System.Collections;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using PCG.Exec;
using PCG.GraphModel;
using PCG.Splines;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Splines;
using UnityEngine.TestTools;

namespace PCG.Terrain.Tests
{
	public sealed class TerrainGradingTests
	{
		[Test]
		public void CutAndFillUseWorldUnitsAcrossBands()
		{
			var grid = PcgTerrainGrid.Create(100, 200, 64, 64, 65, false);
			var path = new TerrainBrush(new Vector3(132, 22, 200), new Vector3(132, 22, 264), 2, 2);
			var heights = new float[65, 65];
			for (int z = 0; z < 65; z++)
			{
				for (int x = 32; x < 65; x++)
				{
					heights[z, x] = .2f;
				}
			}
			var grade = new TerrainGrading(new List<TerrainBrush>(), 5, 0, 0, .5f, 40, heights, 12, 100);
			var raster = new TerrainRaster(grid, 65, new[] { path }, 2, 0, PcgTerrainHeightMode.Alpha,
				System.Array.Empty<float>(), false, default, grade);
			for (int i = raster.BandCount - 1; i >= 0; i--)
			{
				raster.PaintBand(i, default);
			}
			foreach (int z in new[] { 0, 31, 32, 64 })
			{
				Assert.AreEqual(1, raster.Mask[z * 65 + 32]);
				Assert.AreEqual(.5f, raster.Mask[z * 65 + 15], .001f);
				Assert.AreEqual(.5f, raster.Mask[z * 65 + 49], .001f);
				Assert.AreEqual(0, raster.Mask[z * 65 + 64]);
			}
		}

		[Test]
		public void SiteUsesHighestNearbyWaterAndLeavesRemotePointsAlone()
		{
			var center = new Vector3(0, 2, 10);
			var far = new Vector3(0, 2, 90);
			var sites = new List<TerrainBrush> { new(center, center, 4, 4), new(far, far, 4, 4) };
			var water = new List<TerrainBrush>
			{
				new(new Vector3(-10, 19, 0), new Vector3(10, 21, 0), 3, 3),
				new(new Vector3(-10, 15, 2), new Vector3(10, 15, 2), 3, 3)
			};
			var grade = new TerrainGrading(water, 5, 4, 2, 0, 0, null, 0, 1);
			grade.FitSites(sites, -3, default);
			Assert.AreEqual(25, sites[0].A.y);
			Assert.AreEqual(far, sites[1].A);
		}

		[UnityTest]
		public IEnumerator WatershedDrivesSitesAndRoadsInTheSameWorldSpace()
		{
			return UniTask.ToCoroutine(async () =>
			{
				var graph = new PcgExecGraph();
				graph.Bind(new PcgGraphData(), "river-crossing");
				var terrain = new TerrainData { heightmapResolution = 65, size = new Vector3(64, 100, 64) };
				var origin = new Vector3(100, 10, 200);
				try
				{
					var river = AddPath(new float3(132, 30, 200), new float3(132, 30, 264), 8);
					var path = AddPath(new float3(100, 20, 220), new float3(164, 20, 220), 4);
					var basin = (WatershedNode)graph.AddNode(typeof(WatershedNode), Vector2.zero);
					var road = (FlattenAlongSplineNode)graph.AddNode(typeof(FlattenAlongSplineNode), Vector2.zero);
					var pad = (FlattenAroundPointsNode)graph.AddNode(typeof(FlattenAroundPointsNode), Vector2.zero);
					pad.Center = new Vector3(147, 12, 246);
					pad.Freeboard = 2;
					pad.HeightOffset = -1;
					var reader = (TerrainStackSourceNode)graph.AddNode(typeof(TerrainStackSourceNode), Vector2.zero);
					reader.Terrain = terrain;
					reader.TerrainOffset = origin;
					var stack = (TerrainStackSourceNodeExecutor)graph.GetExecutor(reader);
					var water = graph.GetExecutor(basin);
					Assert.IsTrue(graph.Connect(graph.GetExecutor(river).GetOutputPort("Results"), water.GetInputPort("Rivers")));
					Assert.IsTrue(graph.Connect(graph.GetExecutor(path).GetOutputPort("Results"), graph.GetExecutor(road).GetInputPort("Splines")));
					foreach (var layer in new TerrainGradingNode[] { pad, road })
					{
						layer.Terrain = terrain;
						layer.Offset = origin;
						layer.SideSlope = 0;
						layer.BankBlend = 6;
						var target = graph.GetExecutor(layer);
						Assert.IsTrue(graph.Connect(water.GetOutputPort("Channels"), target.GetInputPort("Channels")));
						Assert.IsTrue(graph.Connect(target.GetOutputPort("Layer"), stack.GetInputPort("Layers")));
					}
					foreach (var node in graph.Data.Nodes)
					{
						await graph.GetExecutor(node).ComputeAsync(CancellationToken.None);
					}
					var heights = stack.Surface.Value.GetHeights(0, 0, 65, 65);
					Assert.AreEqual(.22f, heights[46, 47], .0001f);
					Assert.AreEqual(0, heights[20, 32]);
					Assert.AreEqual(0, heights[20, 36]);
					Assert.AreEqual(.05f, heights[20, 39], .0001f);
					Assert.AreEqual(.1f, heights[20, 44], .0001f);
					Assert.AreEqual(0, terrain.GetHeights(47, 46, 1, 1)[0, 0]);
				}
				finally
				{
					foreach (var executor in graph.Executors)
					{
						executor.ReleaseOutputs();
					}
					Object.DestroyImmediate(terrain);
				}

				SplineNode AddPath(float3 a, float3 b, float width)
				{
					var spline = new Spline();
					spline.Add(new BezierKnot(a), TangentMode.Linear);
					spline.Add(new BezierKnot(b), TangentMode.Linear);
					SplineWidthUtility.SetConstant(spline, width);
					var node = (SplineNode)graph.AddNode(typeof(SplineNode), Vector2.zero);
					node.Splines.Add(spline);
					return node;
				}
			});
		}
	}
}

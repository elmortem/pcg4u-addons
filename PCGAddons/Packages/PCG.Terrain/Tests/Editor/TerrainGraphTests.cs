using System.Collections;
using System.Threading;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using PCG.Exec;
using PCG.GraphModel;
using PCG.Splines;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;
using UnityEngine.Splines;
using UnityEngine.TestTools;

namespace PCG.Terrain.Tests
{
	public sealed class TerrainGraphTests
	{
		[UnityTest]
		public IEnumerator CompositePreservesTheSourceAndReleasesItsProxy()
		{
			return UniTask.ToCoroutine(async () =>
			{
				var graph = new PcgExecGraph();
				graph.Bind(new PcgGraphData(), "terrain-composite");
				var terrain = new TerrainData { heightmapResolution = 65, alphamapResolution = 64, size = new Vector3(64, 100, 64) };
				var origin = new Vector3(50, 12, -30);
				var center = origin + new Vector3(32, 50, 32);
				using var assets = new TerrainTestAssets();
				string soil = AssetDatabase.GenerateUniqueAssetPath(assets.Folder + "/TerrainStackTestSoil.terrainlayer");
				string path = AssetDatabase.GenerateUniqueAssetPath(assets.Folder + "/TerrainStackTestPath.terrainlayer");
				var soilLayer = new TerrainLayer();
				var pathLayer = new TerrainLayer();
				try
				{
					AssetDatabase.CreateAsset(soilLayer, soil);
					AssetDatabase.CreateAsset(pathLayer, path);
					terrain.terrainLayers = new[] { soilLayer };
					var paintBase = new float[64, 64, 1];
					for (int z = 0; z < 64; z++)
					{
						for (int x = 0; x < 64; x++)
						{
							paintBase[z, x, 0] = 1;
						}
					}
					terrain.SetAlphamaps(0, 0, paintBase);
					var height = Add<FlattenAroundPointsNode>();
					height.Center = center;
					var color = Add<SplatAroundPointsNode>();
					color.Center = center;
					color.Paint = pathLayer;
					color.Stage = 1;
					var hole = Add<HolesAroundPointsNode>();
					hole.Center = center;
					hole.Stage = 1;
					var reader = (TerrainStackSourceNode)graph.AddNode(typeof(TerrainStackSourceNode), Vector2.zero);
					reader.Terrain = terrain;
					reader.TerrainOffset = origin;
					var lookup = (TerrainStackSourceNodeExecutor)graph.GetExecutor(reader);
					foreach (var node in new TerrainLayerNode[] { height, color, hole })
					{
						Assert.IsTrue(graph.Connect(graph.GetExecutor(node).GetOutputPort("Layer"), lookup.GetInputPort("Layers")));
					}
					foreach (var node in graph.Data.Nodes)
					{
						await graph.GetExecutor(node).ComputeAsync(CancellationToken.None);
					}
					var proxy = lookup.Surface.Value;
					Assert.AreNotSame(terrain, proxy);
					Assert.AreEqual(origin, lookup.Offset.Value);
					Assert.AreEqual(0.5f, proxy.GetHeights(32, 32, 1, 1)[0, 0], 1e-4f);
					Assert.IsTrue(proxy.IsHole(32, 32));
					Assert.AreEqual(1f, proxy.GetAlphamaps(32, 32, 1, 1)[0, 0, 1], 1e-3f);
					Assert.AreEqual(0, terrain.GetHeights(32, 32, 1, 1)[0, 0]);
					Assert.IsFalse(terrain.IsHole(32, 32));
					Assert.AreEqual(1, terrain.alphamapLayers);
					Assert.AreEqual(1f, terrain.GetAlphamaps(32, 32, 1, 1)[0, 0, 0], 1e-3f);
					reader.LimitStage = true;
					reader.BeforeStage = 1;
					await lookup.ComputeAsync(CancellationToken.None);
					Assert.IsTrue(proxy == null);
					var lower = lookup.Surface.Value;
					Assert.AreEqual(1, lower.alphamapLayers);
					Assert.IsFalse(lower.IsHole(32, 32));
					Assert.AreEqual(0.5f, lower.GetHeights(32, 32, 1, 1)[0, 0], 1e-4f);
					lookup.ReleaseOutputs();
					Assert.IsTrue(lower == null);
				}
				finally
				{
					foreach (var executor in graph.Executors)
					{
						executor.ReleaseOutputs();
					}
					Object.DestroyImmediate(terrain);
					AssetDatabase.DeleteAsset(soil);
					AssetDatabase.DeleteAsset(path);
				}

				T Add<T>() where T : TerrainLayerNode
				{
					var node = (T)graph.AddNode(typeof(T), Vector2.zero);
					node.Terrain = terrain;
					node.Offset = origin;
					return node;
				}
			});
		}

		[UnityTest]
		public IEnumerator SplineWidthFollowsDistanceOnUnevenCurves()
		{
			return UniTask.ToCoroutine(async () =>
			{
				var graph = new PcgExecGraph();
				graph.Bind(new PcgGraphData(), "terrain-spline-distance");
				var terrain = new TerrainData { heightmapResolution = 65, alphamapResolution = 64, size = new Vector3(64, 100, 64) };
				try
				{
					var spline = new Spline();
					spline.Add(new BezierKnot(new float3(2, 25, 30), float3.zero, new float3(1, 0, 0)), TangentMode.Broken);
					spline.Add(new BezierKnot(new float3(62, 25, 30), new float3(-40, 0, 0), float3.zero), TangentMode.Broken);
					SplineWidthUtility.SetSamples(spline, new[] { 0f, 1f }, new[] { 4f, 20f });
					var path = (SplineNode)graph.AddNode(typeof(SplineNode), Vector2.zero);
					path.Splines.Add(spline);
					var road = (FlattenAlongSplineNode)graph.AddNode(typeof(FlattenAlongSplineNode), Vector2.zero);
					road.Terrain = terrain;
					road.Falloff = 0;
					var reader = (TerrainStackSourceNode)graph.AddNode(typeof(TerrainStackSourceNode), Vector2.zero);
					reader.Terrain = terrain;
					var pathExec = graph.GetExecutor(path);
					var roadExec = graph.GetExecutor(road);
					var source = (TerrainStackSourceNodeExecutor)graph.GetExecutor(reader);
					Assert.IsTrue(graph.Connect(pathExec.GetOutputPort("Results"), roadExec.GetInputPort("Splines")));
					Assert.IsTrue(graph.Connect(roadExec.GetOutputPort("Layer"), source.GetInputPort("Layers")));
					foreach (var node in graph.Data.Nodes)
					{
						await graph.GetExecutor(node).ComputeAsync(CancellationToken.None);
					}
					var heights = source.Surface.Value.GetHeights(0, 0, 65, 65);
					foreach (var (x, inside, outside) in new[] { (17, 33, 35), (32, 35, 37), (47, 37, 39) })
					{
						Assert.AreEqual(0.25f, heights[inside, x], 1e-4f, $"inside at {x}");
						Assert.AreEqual(0, heights[outside, x], $"outside at {x}");
					}
				}
				finally
				{
					foreach (var executor in graph.Executors)
					{
						executor.ReleaseOutputs();
					}
					Object.DestroyImmediate(terrain);
				}
			});
		}

		[UnityTest]
		public IEnumerator SplineWidthFeedsARealTerrainPort()
		{
			return UniTask.ToCoroutine(async () =>
			{
				var graph = new PcgExecGraph();
				graph.Bind(new PcgGraphData(), "terrain-spline");
				var terrain = new TerrainData { heightmapResolution = 65, alphamapResolution = 64, size = new Vector3(64, 100, 64) };
				try
				{
					var spline = new Spline();
					spline.Add(new BezierKnot(new float3(2, 25, 30)), TangentMode.Linear);
					spline.Add(new BezierKnot(new float3(62, 25, 30)), TangentMode.Linear);
					SplineWidthUtility.SetConstant(spline, 10f);
					var path = (SplineNode)graph.AddNode(typeof(SplineNode), Vector2.zero);
					path.Splines.Add(spline);
					var road = (FlattenAlongSplineNode)graph.AddNode(typeof(FlattenAlongSplineNode), Vector2.zero);
					road.Terrain = terrain;
					road.Falloff = 0;
					road.Width = 2;
					var reader = (TerrainStackSourceNode)graph.AddNode(typeof(TerrainStackSourceNode), Vector2.zero);
					reader.Terrain = terrain;
					var pathExec = graph.GetExecutor(path);
					var roadExec = graph.GetExecutor(road);
					var source = (TerrainStackSourceNodeExecutor)graph.GetExecutor(reader);
					Assert.IsTrue(graph.Connect(pathExec.GetOutputPort("Results"), roadExec.GetInputPort("Splines")));
					Assert.IsTrue(graph.Connect(roadExec.GetOutputPort("Layer"), source.GetInputPort("Layers")));
					foreach (var node in graph.Data.Nodes)
					{
						await graph.GetExecutor(node).ComputeAsync(CancellationToken.None);
					}
					Assert.AreEqual(0.25f, source.Surface.Value.GetHeights(32, 34, 1, 1)[0, 0], 1e-4f);
					Assert.AreEqual(0, source.Surface.Value.GetHeights(32, 36, 1, 1)[0, 0]);
					Assert.AreEqual(0, terrain.GetHeights(32, 34, 1, 1)[0, 0]);
				}
				finally
				{
					foreach (var executor in graph.Executors)
					{
						executor.ReleaseOutputs();
					}
					Object.DestroyImmediate(terrain);
				}
			});
		}
	}
}

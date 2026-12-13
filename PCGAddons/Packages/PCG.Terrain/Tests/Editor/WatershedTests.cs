using System;
using System.Linq;
using System.Threading;
using NUnit.Framework;
using PCG.Exec;
using PCG.GraphModel;
using Cysharp.Threading.Tasks;
using UnityEditor;
using UnityEngine.TestTools;
using System.Collections;
using UnityEngine;

namespace PCG.Terrain.Tests
{
	public sealed class WatershedTests
	{
		private static readonly RiverReach[] Empty = Array.Empty<RiverReach>();

		[Test]
		public void WeatheringDoesNotOpenPondsBesideTheRiver()
		{
			var g = Grid();
			for (int i = 0; i < g.Height.Length; i++)
			{
				g.Height[i] = .12f + Mathf.Max(0, Mathf.Abs(i % 65 - 32) - 10) * .72f;
			}
			var rock = new RockField(1, 1, new[] { Color.black });
			new Watershed(g, default).Erode(River(0), Empty, 2, 20, .8f, 0, rock, 8, 6, 4, 12, .6f);
			Assert.AreEqual(-2f, g.Height[32 * 65 + 32], .001f);
			float lowest = g.Height.Where((h, i) => g.River[i] < .01f).Min();
			Assert.Greater(lowest, 0f);
		}

		[Test]
		public void DeepRunoffPreservesADownhillPathAlongTheValley()
		{
			var g = Grid(.32f);
			var before = g.Height.ToArray();
			new Watershed(g, default).Erode(Empty, Empty, 1, 2, 0, 0, null, 12, 0, 5, 22, .3f);
			int throat = 48 * 65 + 32;
			Assert.Less(g.Height[throat], before[throat] - .5f);
			for (int z = 1; z < 64; z++)
			{
				int i = z * 65 + 32;
				Assert.Less(g.Height[i + 65], g.Height[i]);
			}
		}

		[UnityTest]
		public IEnumerator GenerateWritesOnlyTheConnectedOutputAndPreservesSource()
		{
			return UniTask.ToCoroutine(async () =>
			{
				using var assets = new TerrainTestAssets();
				var graph = new PcgExecGraph();
				graph.Bind(new PcgGraphData(), "rain-output");
				var source = new TerrainData { heightmapResolution = 65, alphamapResolution = 64, size = new Vector3(64, 100, 64) };
				AssetDatabase.CreateAsset(source, assets.Folder + "/Base.asset");
				var map = new float[65,65];
				for (int i = 0; i < 65; i++)
				{
					for (int j = 0; j < 65; j++)
					{
						map[i,j] = .8f - .01f * i;
					}
				}
				source.SetHeights(0, 0, map);
				EditorUtility.SetDirty(source);
				AssetDatabase.SaveAssetIfDirty(source);
				var path = assets.Folder + "/Result.asset";
				var output = PcgTerrainHeightOutput.Create(source, path);
				float initial = source.GetHeight(32, 47);
				try
				{
					var node = (WatershedNode)graph.AddNode(typeof(WatershedNode), Vector2.zero);
					node.Terrain = source;
					node.Catchment = 4;
					var stack = (TerrainStackSourceNode)graph.AddNode(typeof(TerrainStackSourceNode), Vector2.zero);
					stack.Terrain = source;
					var reader = graph.GetExecutor(stack);
					var destination = (TerrainTilesOutputNode)graph.AddNode(typeof(TerrainTilesOutputNode), Vector2.zero);
					destination.SingleOutput = output;
					var writer = graph.GetExecutor(destination);
					var sink = (ResultNodeExecutor)graph.GetExecutor(graph.AddNode(typeof(ResultNode), Vector2.zero));
					Assert.IsTrue(graph.Connect(graph.GetExecutor(node).GetOutputPort("Layer"), reader.GetInputPort("Layers")));
					Assert.IsTrue(graph.Connect(reader.GetOutputPort("Tile"), writer.GetInputPort("Tiles")));
					Assert.IsTrue(graph.Connect(writer.GetOutputPort("ApplyOnGenerate"), sink.GetInputPort("Instances")));
					foreach (var step in new[] { graph.GetExecutor(node), reader, writer })
					{
						await step.ComputeAsync(CancellationToken.None);
					}
					Assert.AreEqual(initial, output.GetHeight(32, 47));
					int before = graph.ComputeEffectiveVersion(reader);
					Assert.IsTrue(await sink.GenerateAsync());
					Assert.AreEqual(before, graph.ComputeEffectiveVersion(reader));
					Assert.Less(output.GetHeight(32, 47), initial - .2f);
					Assert.AreEqual(initial, source.GetHeight(32, 47));
					Undo.PerformUndo();
					Assert.AreEqual(initial, output.GetHeight(32, 47), .004f);
					Undo.PerformRedo();
					Assert.Less(output.GetHeight(32, 47), initial - .2f);
				}
				finally
				{
					foreach (var step in graph.Executors)
					{
						step.ReleaseOutputs();
					}
					foreach (var item in AssetDatabase.LoadAllAssetsAtPath(path))
					{
						Undo.ClearUndo(item);
					}
				}
			});
		}

		private static WatershedGrid Grid(float slope = 0)
		{
			var map = new float[65, 65];
			for (int z = 0; z < 65; z++)
			{
				for (int x = 0; x < 65; x++)
				{
					map[z, x] = (15 + (64 - z + Mathf.Abs(x - 32) * .6f) * slope) / 100;
				}
			}
			return new WatershedGrid(map, new Vector3(-32, -10, -32), new Vector3(64, 100, 64));
		}

		private static RiverReach[] River(float x)
		{
			return new[] { new RiverReach(new Vector3(x, 0, -34), new Vector3(x, 0, 34), 6, 6, .98f) };
		}

		[Test]
		public void BendBuildsAShallowInnerBankAndFormerBedIsHigher()
		{
			var g = Grid();
			new Watershed(g, default).Erode(River(0), River(-20), 3, 6, 1, .88f, null, 8, 0, 0, 30, 0);
			int i = 32 * 65 + 32;
			Assert.AreEqual(-3, g.Height[i], .001f);
			Assert.AreEqual(-.36f, g.Height[i - 20], .001f);
			Assert.Greater(g.Height[i - 4], g.Height[i + 4]);
			Assert.Greater(g.Silt[i - 20], .5f);
			Assert.AreEqual(5, g.Height[i + 25], .001f);
			Assert.AreEqual(0, g.Change[i + 25]);
			Assert.IsTrue(g.Paint(g.Gravel, 128, default).All(v => v >= 0 && v <= 1));
		}

		[Test]
		public void DarkRockCutsDeeperAndTextureRepeatsAcrossNegativeCoordinates()
		{
			var rock = new RockField(2, 1, new[] { Color.black, Color.white });
			Assert.AreEqual(1, rock.Sample(-.25f, 42), 1e-5f);
			Assert.AreEqual(.5f, rock.Sample(0, 0), 1e-5f);
			var dark = Grid(.91f);
			var light = Grid(.91f);
			new Watershed(dark, default).Erode(Empty, Empty, 1, 2, 0, 0,
				new RockField(1, 1, new[] { Color.black }), 12, .63f, 0, 60, .7f);
			new Watershed(light, default).Erode(Empty, Empty, 1, 2, 0, 0,
				new RockField(1, 1, new[] { Color.white }), 12, .63f, 0, 60, .7f);
			Assert.AreEqual(.63f, light.Height[2048] - dark.Height[2048], .002f);
		}

		[Test]
		public void RainAccumulatesInValleyAndIsReproducible()
		{
			var a = Grid(.32f);
			var b = Grid(.32f);
			var before = Grid(.32f);
			foreach (var grid in new[] { a, b })
			{
				new Watershed(grid, default).Erode(Empty, Empty, 1, 2, 0, 0, null, 12, 1, 2, 130, .35f);
			}
			CollectionAssert.AreEqual(a.Height, b.Height);
			int p = 48 * 65 + 32;
			Assert.Greater(before.Height[p] - a.Height[p], before.Height[p + 20] - a.Height[p + 20] + .1f);
			Assert.Greater(a.Silt[p], a.Silt[p + 20]);
			Assert.IsTrue(a.Height.All(float.IsFinite));
		}

		[Test]
		public void DisabledEffectsPreserveSourceAndBadParametersFail()
		{
			var g = Grid(.3f);
			var source = g.Height.ToArray();
			var basin = new Watershed(g, default);
			basin.Erode(Empty, Empty, 1, 3, .8f, 0, null, 4, 0, 0, 1, .2f);
			CollectionAssert.AreEqual(source, g.Height);
			Assert.Throws<ArgumentException>(() => basin.Erode(Empty, Empty, 1, 0, 1, 0, null, 4, 0, 1, 1, 0));
			Assert.Throws<OperationCanceledException>(() =>
				new Watershed(g, new PcgTerrainWork(new CancellationToken(true))).Erode(River(0), Empty,
					1, 3, 0, 0, null, 4, 0, 2, 1, .2f));
		}
	}
}

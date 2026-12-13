using System;
using System.Linq;
using System.Threading;
using NUnit.Framework;
using PCG.Exec;
using PCG.GraphModel;
using PCG.Splines;
using Cysharp.Threading.Tasks;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine.TestTools;
using System.Collections;
using UnityEngine;
using UnityEngine.Splines;

namespace PCG.Terrain.Tests
{
	public sealed class WatershedTests
	{
		private static readonly RiverReach[] Empty = Array.Empty<RiverReach>();

		[UnityTest]
		public IEnumerator ChannelsJoinTheDownhillEndAndPreserveIndependentRivers()
		{
			return UniTask.ToCoroutine(async () =>
			{
				var graph = new PcgExecGraph();
				graph.Bind(new PcgGraphData(), "river-network");
				try
				{
					var main = (SplineNode)graph.AddNode(typeof(SplineNode), Vector2.zero);
					var branches = (SplineNode)graph.AddNode(typeof(SplineNode), Vector2.zero);
					main.Splines.Add(Path(new float3(0, 6, -32), new float3(0, 2, 32)));
					SplineWidthUtility.SetConstant(main.Splines[0], 8);
					branches.Splines.Add(Path(new float3(-5, 5, 0), new float3(-20, 8, 0),
						new float3(-32, 7, 0), new float3(-45, 10, 0)));
					branches.Splines.Add(Path(new float3(6, 5, -16), new float3(6, 3, 20)));
					branches.Splines.Add(Path(new float3(45, 25, -10), new float3(5, 20, -10)));
					var basin = (WatershedNode)graph.AddNode(typeof(WatershedNode), Vector2.zero);
					basin.Width = 2;
					var reader = (WatershedNodeExecutor)graph.GetExecutor(basin);
					foreach (var node in new[] { main, branches })
					{
						var source = graph.GetExecutor(node);
						Assert.IsTrue(graph.Connect(source.GetOutputPort("Results"), reader.GetInputPort("Rivers")));
						await source.ComputeAsync(CancellationToken.None);
					}
					await reader.ComputeAsync(CancellationToken.None);
					var channels = reader.Channels.Value;
					Assert.AreEqual(4, channels.Count);
					Assert.AreEqual(8f, SplineWidthUtility.Evaluate(channels[0], .5f, -1), .001f);
					var branch = channels[1];
					Assert.AreEqual(2f, SplineWidthUtility.Evaluate(branch, 0, -1), .001f);
					Assert.AreEqual(0f, branch[0].Position.x, .001f);
					Assert.AreEqual(4f, branch[0].Position.y, .001f);
					Assert.AreEqual(0f, branch[0].Position.z, .001f);
					for (int i = 1; i < branch.Count; i++)
					{
						Assert.GreaterOrEqual(branch[i].Position.y, branch[i - 1].Position.y);
					}
					Assert.AreEqual(6f, channels[2][channels[2].Count - 1].Position.x, .001f);
					Assert.AreEqual(5f, channels[3][channels[3].Count - 1].Position.x, .001f);
					Assert.AreEqual(-5f, branches.Splines[0][0].Position.x, .001f);
					basin.JoinDistance = 0;
					reader.OnParametersChanged();
					await reader.ComputeAsync(CancellationToken.None);
					Assert.AreEqual(-5f, reader.Channels.Value[1][0].Position.x, .001f);
				}
				finally
				{
					foreach (var step in graph.Executors)
					{
						step.ReleaseOutputs();
					}
				}
			});
		}

		private static Spline Path(params float3[] points)
		{
			var spline = new Spline();
			foreach (var point in points)
			{
				spline.Add(new BezierKnot(point), TangentMode.Linear);
			}
			return spline;
		}

		[UnityTest]
		public IEnumerator ReusingChannelsPreservesWorldSamplesWidthsAndMouths()
		{
			return UniTask.ToCoroutine(async () =>
			{
				var graph = new PcgExecGraph();
				graph.Bind(new PcgGraphData(), "river-tiles");
				try
				{
					var input = (SplineNode)graph.AddNode(typeof(SplineNode), Vector2.zero);
					var origin = new float3(2560, 75, -8192);
					var main = Path(origin + new float3(0, 8, -32), origin + new float3(0, 2, 32));
					SplineWidthUtility.SetSamples(main, new[] { 0f, .5f, 1f }, new[] { 4f, 8f, 14f });
					var branch = Path(origin + new float3(-64, 9, 0), origin + new float3(-5, 6, 0));
					SplineWidthUtility.SetConstant(branch, 1);
					input.Splines.Add(main);
					input.Splines.Add(branch);
					var source = graph.GetExecutor(input);
					var network = (WatershedNodeExecutor)graph.GetExecutor(graph.AddNode(typeof(WatershedNode), Vector2.zero));
					var tile = (WatershedNode)graph.AddNode(typeof(WatershedNode), Vector2.zero);
					tile.JoinDistance = 0;
					tile.Offset = new Vector3(2500, 40, -8250);
					var consumer = (WatershedNodeExecutor)graph.GetExecutor(tile);
					Assert.IsTrue(graph.Connect(source.GetOutputPort("Results"), network.GetInputPort("Rivers")));
					Assert.IsTrue(graph.Connect(network.GetOutputPort("Channels"), consumer.GetInputPort("Rivers")));
					await source.ComputeAsync(CancellationToken.None);
					await network.ComputeAsync(CancellationToken.None);
					await consumer.ComputeAsync(CancellationToken.None);
					var first = network.Channels.Value;
					var second = consumer.Channels.Value;
					Assert.AreEqual(2, first.Count);
					Assert.AreEqual(2, second.Count);
					var mouth = first[1][first[1].Count - 1].Position;
					Assert.AreEqual(origin.x, mouth.x, .001f);
					Assert.AreEqual(origin.y + 5, mouth.y, .001f);
					Assert.AreEqual(origin.z, mouth.z, .001f);
					Assert.AreEqual(8f, SplineWidthUtility.Evaluate(first[0], .5f, -1), .05f);
					Assert.AreEqual(first.GetContentHash(), second.GetContentHash());
					for (int i = 0; i < first.Count; i++)
					{
						Assert.AreEqual(first[i].Count, second[i].Count);
						for (int k = 0; k < first[i].Count; k++)
						{
							Assert.AreEqual(first[i][k].Position, second[i][k].Position);
						}
					}
				}
				finally
				{
					foreach (var step in graph.Executors)
					{
						step.ReleaseOutputs();
					}
				}
			});
		}

		[Test]
		public void SubCellStreamsCutBothSidesOfAnOffsetRectangularGrid()
		{
			var origin = new Vector3(4096, 20, -16384);
			var grid = new WatershedGrid(new float[65, 65], origin, new Vector3(64, 100, 512));
			Array.Fill(grid.Height, 27);
			var a = origin + new Vector3(32.5f, 5, 0);
			var b = origin + new Vector3(32.5f, 5, 512);
			Assert.AreEqual(.75f, RiverReach.MinimumRadius(b - a, grid.Dx, grid.Dz));
			Assert.AreEqual(6f, RiverReach.MinimumRadius(Vector3.right, grid.Dx, grid.Dz));
			var stream = new RiverReach(a, b, .1f, .1f, 0);
			new Watershed(grid, default).Erode(new[] { stream }, Empty, 1, 1, 0, 0, null, 8, 0, 0, 30, 0);
			for (int z = 0; z < 65; z++)
			{
				Assert.Less(grid.Height[z * 65 + 32], 25);
				Assert.Less(grid.Height[z * 65 + 33], 25);
				Assert.Greater(grid.Height[z * 65 + 34], 25);
			}
		}

		[Test]
		public void NarrowTributaryLeavesTheWideBedOpenInEitherOrder()
		{
			var main = River(0)[0];
			var branch = new RiverReach(new Vector3(-32, 0, 0), Vector3.zero, 1, 1, 0);
			var a = Grid();
			var b = Grid();
			new Watershed(a, default).Erode(new[] { main, branch }, Empty, 2, 2, 0, 0, null, 8, 0, 0, 30, 0);
			new Watershed(b, default).Erode(new[] { branch, main }, Empty, 2, 2, 0, 0, null, 8, 0, 0, 30, 0);
			CollectionAssert.AreEqual(a.Height, b.Height);
			CollectionAssert.AreEqual(a.Gravel, b.Gravel);
			CollectionAssert.AreEqual(a.Silt, b.Silt);
			Assert.Less(a.Height[34 * 65 + 29], 0);
		}

		[Test]
		public void DeepCutsBlendIntoTheHillsideBeyondTheNominalBank()
		{
			var g = Grid();
			Array.Fill(g.Height, 22);
			new Watershed(g, default).Erode(River(0), Empty, 2, 2, 0, 0, null, 8, 0, 0, 30, 0);
			for (int x = 7; x <= 32; x++)
			{
				int i = 32 * 65 + 32 + x;
				Assert.That(g.Height[i] - g.Height[i - 1], Is.InRange(0f, 1.2f));
			}
		}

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

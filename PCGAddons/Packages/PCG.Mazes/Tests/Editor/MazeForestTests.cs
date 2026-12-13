using System;
using System.Collections;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using PCG.Exec;
using PCG.GraphModel;
using PCG.Mazes.Graphs;
using PCG.Utilities;
using UnityEngine;
using UnityEngine.TestTools;

namespace PCG.Mazes.Tests
{
	public sealed class MazeForestTests
	{
		private static Graph Make(int count, params int[] pairs)
		{
			var graph = new Graph();
			for (int i = 0; i < count; i++)
			{
				graph.Nodes.Add(new GraphNode(new Vector2(i, i * 2)));
			}
			for (int i = 0; i < pairs.Length; i += 2)
			{
				var edge = new GraphEdge(graph.Nodes[pairs[i]], graph.Nodes[pairs[i + 1]], 5f + i);
				graph.Edges.Add(edge);
				edge.Node1.Edges.Add(edge);
				edge.Node2.Edges.Add(edge);
			}
			return graph;
		}

		private static async UniTask Run(MazeMstGraphNode node, Action<MazeMstGraphNodeExecutor> check, CancellationToken ct = default)
		{
			var data = new PcgGraphData { NextNodeId = 2 };
			node.NodeId = 1;
			data.Nodes.Add(node);
			PcgGraphUpgrade.StampCurrent(data, PcgGraphUpgradeRegistry.Default);
			var graph = new PcgExecGraph();
			graph.Bind(data, Guid.NewGuid().ToString("N"), new PcgNodeAddress(), PcgExecGraphBindOptions.Authoring);
			var executor = (MazeMstGraphNodeExecutor)graph.GetExecutor(1);
			try
			{
				executor.IsComputing = true;
				await executor.ComputeAsync(ct);
				Assert.IsFalse(executor.IsEmpty);
				check(executor);
			}
			finally
			{
				executor.IsComputing = false;
				executor.ReleaseOutputs();
			}
		}

		private static (Vector2, Vector2, float)[] Signature(Graph graph)
		{
			return graph.Edges.Select(e => (e.Node1.Point, e.Node2.Point, e.Weight)).ToArray();
		}

		[UnityTest]
		public IEnumerator TwoBranchesKeepSourceWeightsAndPositiveSeedOrder()
		{
			return UniTask.ToCoroutine(async () =>
			{
				var source = Make(4, 0, 1, 1, 2, 2, 3, 3, 0, 2, 0);
				var before = Signature(source);
				var left = new MazeMstGraphNode { Graph = source, Seed = 17 };
				var right = new MazeMstGraphNode { Graph = source, Seed = 29 };
				Graph a = null;
				Graph b = null;
				await Run(left, e => a = e.Result.Value);
				await Run(right, e => b = e.Result.Value);
				await UniTask.WhenAll(Run(left, e => CollectionAssert.AreEqual(Signature(a), Signature(e.Result.Value))),
					Run(right, e => CollectionAssert.AreEqual(Signature(b), Signature(e.Result.Value))));
				CollectionAssert.AreEqual(before, Signature(source));
				Assert.AreNotSame(a.Nodes[0], source.Nodes[0]);
				Assert.AreNotSame(a.Nodes[0], b.Nodes[0]);
				var random = PcgRandom.Create(17);
				var weights = source.Edges.Select(_ => random.NextFloat()).ToArray();
				foreach (var edge in a.Edges)
				{
					int row = source.Edges.FindIndex(x => x.Node1.Point == edge.Node1.Point && x.Node2.Point == edge.Node2.Point);
					Assert.AreEqual(weights[row], edge.Weight);
				}
			});
		}

		[UnityTest]
		public IEnumerator ForestHasOneLessEdgePerComponentAndOrderedRoots()
		{
			return UniTask.ToCoroutine(async () =>
			{
				var node = new MazeMstGraphNode { Graph = Make(6, 3, 5, 3, 0, 0, 5, 1, 4) };
				Assert.AreEqual(MazeDisconnectedMode.Error, node.Disconnected);
				try
				{
					await Run(node, _ => Assert.Fail("Expected disconnected graph error"));
				}
				catch (ArgumentException error)
				{
					StringAssert.Contains("3 disconnected", error.Message);
				}
				node.Disconnected = MazeDisconnectedMode.Forest;
				await Run(node, e =>
				{
					var output = e.Result.Value;
					Assert.AreEqual(6, output.Nodes.Count);
					Assert.AreEqual(3, output.Edges.Count);
					Assert.AreEqual(4, e.EndPoints.Value.Count);
					Assert.AreEqual(0, output.Nodes[0].Point.x);
					Assert.AreEqual(1, output.Nodes[3].Point.x);
					Assert.AreEqual(2, output.Nodes[5].Point.x);
				});
				node.Disconnected = MazeDisconnectedMode.FirstWithWarning;
				await Run(node, e =>
				{
					Assert.AreEqual(3, e.Result.Value.Nodes.Count);
					Assert.AreEqual(2, e.EndPoints.Value.Count);
					StringAssert.Contains("Warning", e.NodeInfo);
				});
			});
		}

		[UnityTest]
		public IEnumerator EmptySingletonRebindAndCancellationKeepInputs()
		{
			return UniTask.ToCoroutine(async () =>
			{
				var node = new MazeMstGraphNode { Graph = Make(0) };
				await Run(node, e => Assert.AreEqual(0, e.EndPoints.Value.Count));
				node.Graph = Make(1);
				await Run(node, e =>
				{
					Assert.AreEqual(1, e.Result.Value.Nodes.Count);
					Assert.AreEqual(0, e.EndPoints.Value.Count);
				});
				node.Graph = Make(3, 0, 2, 1, 0, 2, 1);
				var before = Signature(node.Graph);
				foreach (int seed in new[] { 0, -1, int.MinValue })
				{
					node.Seed = seed;
					Graph first = null;
					await Run(node, e => first = e.Result.Value);
					await Run(node, e => CollectionAssert.AreEqual(Signature(first), Signature(e.Result.Value)));
					Assert.AreEqual(seed, node.Seed);
				}
				try
				{
					await Run(node, e => Assert.Fail("Expected cancellation"), new CancellationToken(true));
				}
				catch (OperationCanceledException)
				{
					CollectionAssert.AreEqual(before, Signature(node.Graph));
				}
			});
		}

		[Test]
		public void LegacyGraphsUseFirstComponentOnlyOnce()
		{
			var node = new MazeMstGraphNode { NodeId = 1 };
			var data = new PcgGraphData { NextNodeId = 2 };
			data.Nodes.Add(node);
			var version = new PcgLibraryVersion { Library = "com.elmortem.pcg.mazes", Format = 1 };
			data.LibraryVersions.Add(version);
			PcgGraphUpgrade.Run(data, null, PcgGraphUpgradeRegistry.Default, false);
			Assert.AreEqual(2, version.Format);
			Assert.AreEqual(MazeDisconnectedMode.FirstWithWarning, node.Disconnected);
			node.Disconnected = MazeDisconnectedMode.Forest;
			PcgGraphUpgrade.Run(data, null, PcgGraphUpgradeRegistry.Default, false);
			Assert.AreEqual(MazeDisconnectedMode.Forest, node.Disconnected);
		}
	}
}

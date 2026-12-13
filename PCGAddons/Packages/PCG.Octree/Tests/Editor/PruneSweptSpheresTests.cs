using System;
using System.Collections;
using System.Threading;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using PCG.Collections;
using PCG.Exec;
using PCG.GraphModel;
using PCG.Points;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.TestTools;

namespace PCG.Octree.Tests
{
	public sealed class PruneSweptSpheresTests
	{
		private static void Add(PcgPointCloud cloud, float3 start, float3? end = null, float radius = 1, int priority = 0, string key = "")
		{
			int row = cloud.Count;
			cloud.Add(new PointData { Position = start, Scale = 7, Normal = math.up() });
			cloud.Attributes.Set("radius", row, radius);
			cloud.Attributes.Set("end", row, end ?? start);
			cloud.Attributes.Set("id", row, row);
			cloud.Attributes.Set("rank", row, priority);
			cloud.Attributes.SetManaged("key", row, key);
		}

		private static async UniTask Run(PruneSweptSpheresNode node, Action<PruneSweptSpheresNodeExecutor> verify,
			PcgComponent host = null)
		{
			var data = new PcgGraphData();
			node.NodeId = data.NextNodeId++;
			data.Nodes.Add(node);
			PcgGraphUpgrade.StampCurrent(data, PcgGraphUpgradeRegistry.Default);
			var graph = new PcgExecGraph { Host = host };
			graph.Bind(data, Guid.NewGuid().ToString("N"), new PcgNodeAddress(), PcgExecGraphBindOptions.Authoring);
			var executor = (PruneSweptSpheresNodeExecutor)graph.GetExecutor(node);
			try
			{
				executor.IsComputing = true;
				await executor.ComputeAsync(CancellationToken.None);
				Assert.IsFalse(executor.IsEmpty);
				Assert.AreEqual(node.Points.Count, executor.Accepted.TotalPointCount() + executor.Rejected.TotalPointCount());
				Assert.AreEqual(executor.Rejected.TotalPointCount(), executor.Conflicts.Value.Count);
				verify(executor);
			}
			finally
			{
				executor.IsComputing = false;
				executor.ReleaseOutputs();
			}
		}

		[UnityTest]
		public IEnumerator CrossingParallelTangentAndSeparatedPaths()
		{
			return UniTask.ToCoroutine(async () =>
			{
				var node = new PruneSweptSpheresNode { EndSelector = "end" };
				Add(node.Points, new float3(-5, 0, 0), new float3(5, 0, 0));
				Add(node.Points, new float3(0, 0, -5), new float3(0, 0, 5));
				Add(node.Points, new float3(-5, 2, 0), new float3(5, 2, 0));
				Add(node.Points, new float3(5, 3, 0), new float3(-5, 3, 0));
				Add(node.Points, new float3(-5, 8, 0), new float3(5, 8, 0));
				await Run(node, e =>
				{
					CollectionAssert.AreEqual(new[] { 0, 2, 4 }, e.Accepted.Value.Attributes.GetColumn<int>("id").Values);
					CollectionAssert.AreEqual(new[] { 1, 3 }, e.Rejected.Value.Attributes.GetColumn<int>("id").Values);
					var table = e.Conflicts.Value;
					Assert.AreEqual(0, table.Get<int>("winnerRow", 0));
					Assert.AreEqual(2, table.Get<int>("winnerRow", 1));
					Assert.AreEqual(0, table.Get<float>("distance", 0));
					Assert.AreEqual(1, table.Get<float>("deficit", 1));
				});
			});
		}

		[UnityTest]
		public IEnumerator PriorityTieTupleAndOriginalOrder()
		{
			return UniTask.ToCoroutine(async () =>
			{
				var node = new PruneSweptSpheresNode { PrioritySelector = "rank", TieSelectors = "key, id" };
				Add(node.Points, 0, priority: 16777216, key: "A");
				Add(node.Points, 0, priority: 16777217, key: "Z");
				Add(node.Points, 0, priority: 16777217, key: "B");
				Add(node.Points, 0, priority: 16777217, key: "B");
				await Run(node, e =>
				{
					Assert.AreEqual(2, e.Accepted.Value.Attributes.Get<int>("id", 0));
					CollectionAssert.AreEqual(new[] { 0, 1, 3 }, e.Conflicts.Value.GetColumn<int>("loserRow").Values);
					CollectionAssert.AreEqual(new[] { 2, 2, 2 }, e.Conflicts.Value.GetColumn<int>("winnerRow").Values);
				});
			});
		}

		[UnityTest]
		public IEnumerator FirstFixedBlockerWinsAndRejectedRowsCannotBlock()
		{
			return UniTask.ToCoroutine(async () =>
			{
				var node = new PruneSweptSpheresNode { Clearance = 0.5f };
				Add(node.Fixed, new float3(-2, 0, 0));
				Add(node.Fixed, new float3(-1, 0, 0));
				Add(node.Points, 0);
				Add(node.Points, new float3(1.5f, 0, 0));
				Add(node.Points, new float3(3, 0, 0));
				Add(node.Points, new float3(4, 0, 0));
				await Run(node, e =>
				{
					var table = e.Conflicts.Value;
					Assert.IsTrue(table.Get<bool>("winnerFixed", 0));
					Assert.AreEqual(0, table.Get<int>("winnerRow", 0));
					Assert.AreEqual(0.5f, table.Get<float>("deficit", 0));
					Assert.IsFalse(table.Get<bool>("winnerFixed", 1));
					Assert.AreEqual(1, table.Get<int>("winnerRow", 1));
					CollectionAssert.AreEqual(new[] { 1, 3 }, e.Accepted.Value.Attributes.GetColumn<int>("id").Values);
				});
			});
		}

		[UnityTest]
		public IEnumerator HostTransformsTheSegmentButRadiiRemainInMetres()
		{
			return UniTask.ToCoroutine(async () =>
			{
				var root = new GameObject("Envelope test") { hideFlags = HideFlags.HideAndDontSave };
				try
				{
					var host = root.AddComponent<PcgComponent>();
					root.transform.position = new Vector3(40, 10, 20);
					root.transform.rotation = Quaternion.Euler(0, 90, 0);
					root.transform.localScale = new Vector3(3, 1, 2);
					var node = new PruneSweptSpheresNode { EndSelector = "end" };
					Add(node.Points, 0, new float3(1, 0, 0));
					Add(node.Points, new float3(2, 0, 0));
					Add(node.Points, new float3(1.5f, 0, 0));
					await Run(node, e =>
					{
						Assert.AreEqual(2, e.Accepted.Value.Count);
						Assert.AreEqual(0, e.Conflicts.Value.Get<int>("winnerRow", 0));
						Assert.AreEqual(1.5f, e.Conflicts.Value.Get<float>("distance", 0), 0.0001f);
					}, host);
				}
				finally
				{
					UnityEngine.Object.DestroyImmediate(root);
				}
			});
		}

		[UnityTest]
		public IEnumerator EmptyAndInvalidGeometry()
		{
			return UniTask.ToCoroutine(async () =>
			{
				var node = new PruneSweptSpheresNode();
				await Run(node, e => Assert.IsTrue(e.Conflicts.Value.HasColumn("deficit")));
				foreach (var value in new[] { 0f, -1f, float.NaN, float.PositiveInfinity })
				{
					node = new PruneSweptSpheresNode();
					Add(node.Points, 0, radius: value);
					try
					{
						await Run(node, e => Assert.Fail("Expected invalid radius"));
					}
					catch (ArgumentException ex)
					{
						StringAssert.Contains("radius", ex.Message);
					}
				}
			});
		}

		[UnityTest]
		public IEnumerator StaticSpheresMatchOrderedBruteForceAcrossBlocks()
		{
			return UniTask.ToCoroutine(async () =>
			{
				var node = new PruneSweptSpheresNode { Clearance = 0.25f };
				var random = new Unity.Mathematics.Random(4356);
				var winners = new System.Collections.Generic.List<int>();
				var blockers = new System.Collections.Generic.List<int>();
				for (int i = 0; i < 600; i++)
				{
					var position = random.NextFloat3(-5, 5);
					float radius = random.NextFloat(0.1f, 1.2f);
					Add(node.Points, position, radius: radius);
					int blocker = winners.FindIndex(j =>
					{
						double gap = (double)node.Points.Attributes.Get<float>("radius", j) + radius + node.Clearance;
						return math.lengthsq((double3)node.Points[j].Position - position) < gap * gap;
					});
					if (blocker >= 0)
					{
						blockers.Add(winners[blocker]);
					}
					else
					{
						winners.Add(i);
					}
				}
				await Run(node, e =>
				{
					CollectionAssert.AreEqual(winners, e.Accepted.Value.Attributes.GetColumn<int>("id").Values);
					CollectionAssert.AreEqual(blockers, e.Conflicts.Value.GetColumn<int>("winnerRow").Values);
				});
			});
		}

		[UnityTest]
		public IEnumerator InputCollectionsKeepTagsAndRowsAcrossWorkerBlocks()
		{
			return UniTask.ToCoroutine(async () =>
			{
				var data = new PcgGraphData { NextNodeId = 3 };
				data.Nodes.Add(new PruneSweptSpheresNode { NodeId = 1 });
				data.Nodes.Add(new PruneSweptSpheresNode { NodeId = 2, PrioritySelector = "@Data.priority" });
				data.Edges.Add(new PcgEdge { FromNodeId = 1, FromPort = "Accepted", ToNodeId = 2, ToPort = "Points" });
				PcgGraphUpgrade.StampCurrent(data, PcgGraphUpgradeRegistry.Default);
				var graph = new PcgExecGraph();
				graph.Bind(data, Guid.NewGuid().ToString("N"), new PcgNodeAddress(), PcgExecGraphBindOptions.Authoring);
				var source = (PruneSweptSpheresNodeExecutor)graph.GetExecutor(1);
				var executor = (PruneSweptSpheresNodeExecutor)graph.GetExecutor(2);
				try
				{
					for (int layer = 0; layer < 2; layer++)
					{
						var cloud = new PcgPointCloud();
						for (int i = 0; i < 200; i++)
						{
							Add(cloud, new float3(i * 4, 0, 0));
						}
						var element = PcgElement.Create(cloud);
						element.DataAttributes.Set("priority", 0, layer);
						element.Tags.Add("layer" + layer);
						source.PublishElement("Accepted", cloud, element);
					}
					executor.IsComputing = true;
					await executor.ComputeAsync(CancellationToken.None);
					Assert.AreEqual(2, executor.Accepted.Collection.Count);
					Assert.AreEqual(200, executor.Rejected.TotalPointCount());
					Assert.AreEqual(0, executor.Accepted.Value.Count);
					Assert.IsTrue(executor.Rejected.Collection.Elements[0].Tags.Contains("layer0"));
					Assert.AreEqual(1, executor.Accepted.Collection.Elements[1].DataAttributes.Get<int>("priority", 0));
					var table = executor.Conflicts.Value;
					for (int i = 0; i < 200; i++)
					{
						Assert.AreEqual(0, table.Get<int>("loserElement", i));
						Assert.AreEqual(1, table.Get<int>("winnerElement", i));
						Assert.AreEqual(i, table.Get<int>("winnerRow", i));
					}
				}
				finally
				{
					executor.IsComputing = false;
					executor.ReleaseOutputs();
					source.ReleaseOutputs();
				}
			});
		}
	}
}

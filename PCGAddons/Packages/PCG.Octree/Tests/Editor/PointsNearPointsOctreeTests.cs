using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using PCG.Exec;
using PCG.GraphModel;
using PCG.Points;
using Unity.Mathematics;
using UnityEngine.TestTools;

namespace PCG.Octree.Tests
{
	public sealed class PointsNearPointsOctreeTests
	{
		private const string Library = "com.elmortem.pcg.octree";

		private static PcgPointCloud Cloud(params float3[] positions)
		{
			var result = new PcgPointCloud();
			foreach (var position in positions)
			{
				result.Add(new PointData { Position = position, Scale = 1f });
				result.Attributes.Set("row", result.Count - 1, result.Count - 1);
			}
			return result;
		}

		private static PcgExecGraph Bind(params PointsNearPointsOctreeNode[] nodes)
		{
			var data = new PcgGraphData();
			foreach (var node in nodes)
			{
				node.NodeId = data.NextNodeId++;
				data.Nodes.Add(node);
			}

			PcgGraphUpgrade.StampCurrent(data, PcgGraphUpgradeRegistry.Default);
			var graph = new PcgExecGraph();
			graph.Bind(data, Guid.NewGuid().ToString("N"), new PcgNodeAddress(), PcgExecGraphBindOptions.Authoring);
			return graph;
		}

		private static async UniTask Check(PointsNearPointsOctreeNode node, Action<PointsNearPointsOctreeNodeExecutor> check)
		{
			var executor = (PointsNearPointsOctreeNodeExecutor)Bind(node).GetExecutor(node);
			try
			{
				executor.IsComputing = true;
				await executor.ComputeAsync(CancellationToken.None);
				Assert.IsFalse(executor.IsEmpty);
				check(executor);
			}
			finally
			{
				executor.IsComputing = false;
				executor.ReleaseOutputs();
			}
		}

		private static int[] Rows(PcgPointCloud cloud)
		{
			Assert.IsNotNull(cloud);
			Assert.AreEqual(cloud.Count, cloud.Attributes.Count);
			var rows = new int[cloud.Count];
			for (int i = 0; i < rows.Length; i++)
			{
				rows[i] = cloud.Attributes.Get<int>("row", i);
			}
			return rows;
		}

		[UnityTest]
		public IEnumerator UpgradePreservesLegacyDiameterAndCoincidenceOnce()
		{
			return UniTask.ToCoroutine(async () =>
			{
				var node = new PointsNearPointsOctreeNode
				{
					NodeId = 1,
					Radius = 2f,
					Points = Cloud(float3.zero, new float3(0f, 3f, 0f), new float3(0f, 0f, 4.01f)),
					OtherPoints = Cloud(float3.zero)
				};
				Assert.AreEqual(PcgOctreeDistanceMode.Radius, node.DistanceMode);
				Assert.AreEqual(PcgOctreeCoincident.ExcludeSameRow, node.Coincident);
				var graph = new PcgGraphData { NextNodeId = 2 };
				graph.Nodes.Add(node);
				var version = new PcgLibraryVersion { Library = Library, Format = 1 };
				graph.LibraryVersions.Add(version);
				PcgGraphUpgrade.Run(graph, null, PcgGraphUpgradeRegistry.Default, false);
				Assert.AreEqual(2, version.Format);
				Assert.AreEqual(PcgOctreeDistanceMode.LegacyDiameter, node.DistanceMode);
				Assert.AreEqual(PcgOctreeCoincident.IgnoreEqualPosition, node.Coincident);
				await Check(node, e => CollectionAssert.AreEqual(new[] { 1 }, Rows(e.NearPoints.Value)));

				node.Coincident = PcgOctreeCoincident.Include;
				PcgGraphUpgrade.Run(graph, null, PcgGraphUpgradeRegistry.Default, false);
				Assert.AreEqual(PcgOctreeCoincident.Include, node.Coincident);
			});
		}

		[UnityTest]
		public IEnumerator RadiusIsInclusiveInThreeDimensionsAndRespectsAbsoluteScale()
		{
			return UniTask.ToCoroutine(async () =>
			{
				foreach (var axis in new[] { new float3(1, 0, 0), new float3(0, 1, 0), new float3(0, 0, 1) })
				{
					var node = new PointsNearPointsOctreeNode
					{
						Points = Cloud(float3.zero, 1.99f * axis, 2f * axis, 2.01f * axis, 3f * axis, new float3(1.5f, 1.5f, 0)),
						OtherPoints = Cloud(float3.zero),
						Radius = 2f
					};
					await Check(node, e =>
					{
						CollectionAssert.AreEqual(new[] { 0, 1, 2 }, Rows(e.NearPoints.Value));
						CollectionAssert.AreEqual(new[] { 3, 4, 5 }, Rows(e.Results.Value));
					});
				}

				var scaled = new PointsNearPointsOctreeNode
				{
					Points = Cloud(float3.zero, new float3(0f, 0.01f, 0f), new float3(0f, 3f, 0f)),
					OtherPoints = Cloud(float3.zero),
					Radius = 2f,
					UseScale = true
				};
				for (int i = 0; i < scaled.Points.Count; i++)
				{
					var point = scaled.Points[i];
					point.Scale = i == 2 ? -1.5f : 0f;
					scaled.Points[i] = point;
				}
				await Check(scaled, e => CollectionAssert.AreEqual(new[] { 0, 2 }, Rows(e.NearPoints.Value)));
			});
		}

		[UnityTest]
		public IEnumerator EmptyOtherAndZeroRadiusKeepBothOutputsAndDistinctRows()
		{
			return UniTask.ToCoroutine(async () =>
			{
				var node = new PointsNearPointsOctreeNode { Radius = 0f };
				await Check(node, e =>
				{
					CollectionAssert.IsEmpty(Rows(e.NearPoints.Value));
					CollectionAssert.IsEmpty(Rows(e.Results.Value));
				});

				node.Points = Cloud(float3.zero, float3.zero, new float3(1e-25f, 0f, 0f));
				await Check(node, e =>
				{
					CollectionAssert.IsEmpty(Rows(e.NearPoints.Value));
					CollectionAssert.AreEqual(new[] { 0, 1, 2 }, Rows(e.Results.Value));
					Assert.IsTrue(e.NearPoints.Value.Attributes.HasColumn("row"));
				});

				node.OtherPoints = node.Points;
				await Check(node, e => CollectionAssert.AreEqual(new[] { 0, 1 }, Rows(e.NearPoints.Value)));
				node.Coincident = PcgOctreeCoincident.Include;
				await Check(node, e => CollectionAssert.AreEqual(new[] { 0, 1, 2 }, Rows(e.NearPoints.Value)));
				node.Coincident = PcgOctreeCoincident.IgnoreEqualPosition;
				await Check(node, e => CollectionAssert.IsEmpty(Rows(e.NearPoints.Value)));
			});
		}

		[UnityTest]
		public IEnumerator SharedOutputOnBothPortsExcludesOnlyTheSameElementAndRow()
		{
			return UniTask.ToCoroutine(async () =>
			{
				var first = new PointsNearPointsOctreeNode { Points = Cloud(float3.zero, new float3(1f, 0f, 0f)) };
				var second = new PointsNearPointsOctreeNode { Points = Cloud(float3.zero) };
				var target = new PointsNearPointsOctreeNode { Radius = 0f };
				var graph = Bind(first, second, target);
				var executor = (PointsNearPointsOctreeNodeExecutor)graph.GetExecutor(target);
				try
				{
					var output = graph.GetExecutor(first).GetOutputPort("Results");
					Assert.IsTrue(graph.Connect(output, executor.GetInputPort("Points")));
					Assert.IsTrue(graph.Connect(output, executor.GetInputPort("OtherPoints")));
					Assert.IsTrue(graph.Connect(graph.GetExecutor(second).GetOutputPort("Results"), executor.GetInputPort("Points")));
					await PcgComputeSystem.ResolveAsync(executor);
					Assert.IsFalse(executor.IsEmpty);
					Assert.AreEqual(2, executor.Results.Collection.Count);
					Assert.AreEqual(2, executor.NearPoints.Collection.Count);
					CollectionAssert.AreEqual(new[] { 0, 1 }, Rows(executor.Results.Value));
					CollectionAssert.IsEmpty(Rows(executor.NearPoints.Value));
					CollectionAssert.AreEqual(new[] { 0 }, Rows((PcgPointCloud)executor.NearPoints.Collection.Elements[1].Data));
					Assert.AreEqual(2, executor.PointsCount);
					executor.ShowResults = false;
					Assert.AreEqual(1, executor.PointsCount);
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

		[UnityTest]
		public IEnumerator MatchesBruteForceWithSeparateAndSharedClouds()
		{
			return UniTask.ToCoroutine(async () =>
			{
				var random = new Unity.Mathematics.Random(43813);
				var positions = new float3[257];
				for (int i = 0; i < positions.Length; i++)
				{
					positions[i] = random.NextFloat3(-10f, 10f);
				}

				var node = new PointsNearPointsOctreeNode
				{
					Radius = 2f, WorldSize = 1f, WorldCenter = float3.zero, Points = Cloud(positions), RemoveThemselves = true
				};
				for (int i = 0; i < positions.Length; i++)
				{
					positions[i] = random.NextFloat3(-10f, 10f);
				}

				foreach (var other in new[] { Cloud(positions), node.Points })
				{
					node.OtherPoints = other;
					var results = new List<int>();
					var near = new List<int>();
					for (int i = 0; i < node.Points.Count; i++)
					{
						float3 position = node.Points[i].Position;
						bool hit = false;
						for (int j = 0; j < other.Count; j++)
						{
							if (ReferenceEquals(node.Points, other) && i == j)
							{
								continue;
							}
							hit |= math.distancesq(position, other[j].Position) <= 4f;
						}
						hit |= results.Exists(j => math.distancesq(position, node.Points[j].Position) <= 4f);
						(hit ? near : results).Add(i);
					}
					await Check(node, e =>
					{
						CollectionAssert.AreEqual(results, Rows(e.Results.Value));
						CollectionAssert.AreEqual(near, Rows(e.NearPoints.Value));
					});
				}
			});
		}

		[UnityTest]
		public IEnumerator SelfPruningCrossesBlocksAndSkipsRejectedPointsAtDifferentWorkerCounts()
		{
			return UniTask.ToCoroutine(async () =>
			{
				var positions = new float3[4099];
				for (int i = 0; i < positions.Length; i++)
				{
					positions[i] = new float3(i * 3f, 0f, 0f);
				}

				positions[4096] = positions[4095] + new float3(1f, 0f, 0f);
				positions[4097] = positions[4095] + new float3(2f, 0f, 0f);
				positions[1] = new float3(1f, 0f, 0f);
				var node = new PointsNearPointsOctreeNode
				{
					Points = Cloud(positions),
					OtherPoints = Cloud(new float3(-1f, 0f, 0f)),
					Radius = 1f,
					RemoveThemselves = true
				};
				int original = PcgWorkerScheduler.MaxConcurrency;
				try
				{
					for (int run = 0; run < 20; run++)
					{
						PcgWorkerScheduler.Configure(run % 2 == 0 ? 1 : 4);
						await Check(node, e =>
						{
							CollectionAssert.AreEqual(new[] { 0, 4096 }, Rows(e.NearPoints.Value));
							Assert.AreEqual(positions.Length - 2, e.Results.Value.Count);
							int index = 0;
							foreach (int row in Rows(e.Results.Value))
							{
								Assert.AreEqual(index < 4095 ? index + 1 : index + 2, row);
								index++;
							}
						});
					}
				}
				finally
				{
					PcgWorkerScheduler.Configure(original);
				}
			});
		}

		[UnityTest]
		public IEnumerator InvalidRadiusFailsEvenWithoutNeighbors()
		{
			return UniTask.ToCoroutine(async () =>
			{
				foreach (float radius in new[] { -1f, float.NaN, float.PositiveInfinity })
				{
					var node = new PointsNearPointsOctreeNode { Radius = radius };
					try
					{
						await Check(node, _ => Assert.Fail("Expected a radius error."));
					}
					catch (ArgumentException e)
					{
						StringAssert.Contains("Radius", e.Message);
					}
				}
			});
		}
	}
}

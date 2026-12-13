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
using UnityEngine;
using UnityEngine.Splines;
using UnityEngine.TestTools;

namespace PCG.Splines.Tests
{
	public sealed class CheckRouteEnvelopeTests
	{
		private CheckRouteEnvelopeNode _node;
		private CheckRouteEnvelopeNodeExecutor _exec;

		[SetUp]
		public void SetUp()
		{
			var data = new PcgGraphData();
			_node = new CheckRouteEnvelopeNode { NodeId = data.NextNodeId++ };
			data.Nodes.Add(_node);
			PcgGraphUpgrade.StampCurrent(data, PcgGraphUpgradeRegistry.Default);
			var graph = new PcgExecGraph();
			graph.Bind(data, Guid.NewGuid().ToString("N"), new PcgNodeAddress(), PcgExecGraphBindOptions.Authoring);
			_exec = (CheckRouteEnvelopeNodeExecutor)graph.GetExecutor(_node);
		}

		[TearDown]
		public void Release()
		{
			_exec.ReleaseOutputs();
		}

		private static Spline Line(params float3[] points)
		{
			return new Spline(Array.ConvertAll(points, point => new BezierKnot(point)));
		}

		private void Obstacle(float3 center, float3 extents, float angle = 0, float scale = 1)
		{
			var cloud = _node.Obstacles;
			cloud.Add(new PointData { Position = center, Normal = math.up(), Angle = angle, Scale = scale, Density = 1 });
			cloud.Attributes.Set(PcgPointAttributes.BoundsExtents, cloud.Count - 1, extents);
		}

		private void Edge(float3 a, float3 b, int from, int to, bool exit)
		{
			int row = _node.Routes.Count;
			_node.Routes.Add(Line(a, b));
			_node.Routes.Attributes.Set(_node.StartKey, row, from);
			_node.Routes.Attributes.Set(_node.EndKey, row, to);
			_node.Routes.Attributes.Set("isExit", row, exit);
		}

		private async UniTask Compute()
		{
			_exec.IsComputing = true;
			try
			{
				await _exec.ComputeAsync(CancellationToken.None);
			}
			finally
			{
				_exec.IsComputing = false;
			}
		}

		[UnityTest]
		public IEnumerator BridgeClearsButBeamTouchingTopBlocksAndPreservesRouteRows()
		{
			return UniTask.ToCoroutine(async () =>
			{
				_node.Routes.Add(Line(default, new float3(0, 0, 10)));
				_node.Routes.Attributes.Set("lane", 0, 7);
				Obstacle(new float3(0, 4, 5), new float3(5, 0.5f, 1));
				await Compute();
				Assert.IsTrue(_exec.Valid.Value);
				Assert.AreEqual(7, _exec.Clear.Value.Attributes.Get<int>("lane", 0));
				Assert.AreEqual(1.5f, _exec.Reachability.Value.Get<float>("clearance", 0), 0.001);
				Obstacle(new float3(0, 2.25f, 5), new float3(4, 0.25f, 0.01f));
				await Compute();
				Assert.IsFalse(_exec.Valid.Value);
				Assert.AreEqual(7, _exec.Blocked.Value.Attributes.Get<int>("lane", 0));
				Assert.AreEqual(1, _exec.Contacts.Value.Count);
				Assert.AreEqual(1, _exec.Contacts.Value.Attributes.Get<int>("obstacleIndex", 0));
				Assert.AreEqual("Contact", _exec.Contacts.Value.Attributes.GetManaged<string>("reason", 0));
				Assert.AreEqual(1, _exec.Contacts.Value[0].Position.y, 0.001);
			});
		}

		[UnityTest]
		public IEnumerator ThinPostsBetweenSamplesMatchDenseReferenceWalk()
		{
			return UniTask.ToCoroutine(async () =>
			{
				_node.MaxStep = 24;
				_node.Precision = 0.0005f;
				_node.Size = new Vector3(0.1f, 1, 0.04f);
				_node.Pivot = Vector3.zero;
				var expected = new List<int>();
				for (int lane = 0; lane < 20; lane++)
				{
					var a = new float3(lane * 3, 0, 0);
					_node.Routes.Add(Line(a, a + new float3(0, 0, 20)));
					var post = a + new float3(lane % 3 == 0 ? 0.2f : 0.02f, 0, 1.161f + lane * 0.891f);
					var half = new float3(0.003f, 1, 0.003f);
					Obstacle(post, half);
					for (int step = 0; step <= 20000; step++)
					{
						var center = a + new float3(0, 0, step * 0.001f);
						if (math.all(math.abs(post - center) <= half + (float3)_node.Size * 0.5f))
						{
							expected.Add(lane);
							break;
						}
					}
				}
				await Compute();
				var contacts = _exec.Contacts.Value;
				Assert.AreEqual(expected.Count, contacts.Count);
				for (int i = 0; i < contacts.Count; i++)
				{
					int lane = expected[i];
					Assert.AreEqual(lane, contacts.Attributes.Get<int>("routeIndex", i));
					Assert.AreEqual(lane, contacts.Attributes.Get<int>("obstacleIndex", i));
					Assert.AreEqual("Contact", contacts.Attributes.GetManaged<string>("reason", i));
					Assert.LessOrEqual(math.abs(contacts[i].Position.z - _node.Obstacles[lane].Position.z), 0.0231f);
				}
			});
		}

		[UnityTest]
		public IEnumerator RotationSweepsForwardOverhangPastCorner()
		{
			return UniTask.ToCoroutine(async () =>
			{
				_node.Size = Vector3.one * 0.05f;
				_node.Pivot = Vector3.forward * 2;
				_node.Routes.Add(Line(new float3(0, 0, -3), default, new float3(3, 0, 0)));
				Obstacle(new float3(1.414f, 0, 1.414f), new float3(0.02f));
				await Compute();
				Assert.AreEqual("Contact", _exec.Reachability.Value.GetManaged<string>("reason", 0));
				Assert.AreEqual(3, _exec.Reachability.Value.Get<float>("arc", 0), 0.001);
			});
		}

		[UnityTest]
		public IEnumerator ObstacleUsesOrientedScaledOffsetAndMargin()
		{
			return UniTask.ToCoroutine(async () =>
			{
				_node.Routes.Add(Line(default, new float3(0, 0, 8)));
				Obstacle(new float3(4.25f, 1, 4), new float3(0.1f, 0.25f, 0.25f), 90, 2);
				var attributes = _node.Obstacles.Attributes;
				attributes.Set(PcgPointAttributes.BoundsCenter, 0, new float3(0, 0, -0.5f));
				attributes.Set(PcgPointAttributes.Scale3, 0, new float3(1, 1, 2));
				await Compute();
				Assert.IsTrue(_exec.Valid.Value);
				_node.Margin = new Vector3(0.26f, 0, 0);
				await Compute();
				Assert.AreEqual("Contact", _exec.Reachability.Value.GetManaged<string>("reason", 0));
			});
		}

		[UnityTest]
		public IEnumerator GradeAndHorizontalRadiusRejectUnobstructedRoutes()
		{
			return UniTask.ToCoroutine(async () =>
			{
				_node.MaxGrade = 0.2f;
				_node.MinRadius = 2;
				_node.Routes.Add(Line(default, new float3(0, 3, 10)));
				_node.Routes.Add(new Spline(new[]
				{
					new BezierKnot(default, default, new float3(0, 0, 1.333f), quaternion.identity),
					new BezierKnot(new float3(2, 0, 0), new float3(0, 0, 1.333f), default, quaternion.identity)
				}));
				_node.Routes.Add(Line(default, new float3(0, 1, 10)));
				await Compute();
				Assert.AreEqual("Grade", _exec.Reachability.Value.GetManaged<string>("reason", 0));
				Assert.AreEqual("Radius", _exec.Reachability.Value.GetManaged<string>("reason", 1));
				Assert.AreEqual("Clear", _exec.Reachability.Value.GetManaged<string>("reason", 2));
			});
		}

		[UnityTest]
		public IEnumerator DirectedSearchCountsOnlyUniqueReachableExits()
		{
			return UniTask.ToCoroutine(async () =>
			{
				_node.RequiredExits = 2;
				_node.StartKey = "from";
				_node.EndKey = "to";
				await Compute();
				Assert.IsFalse(_exec.Valid.Value);
				Assert.IsFalse(_exec.IsEmpty);
				Assert.AreEqual(0, _exec.Reachability.Value.Count);
				var b = new float3(0, 0, 10);
				Edge(default, b, 0, 1, true);
				Edge(default, b, 0, 1, true);
				Edge(new float3(-5, 0, 5), new float3(5, 0, 5), 2, 3, true);
				Edge(new float3(0, 0, 20), b, 4, 1, false);
				Edge(b, new float3(10, 0, 10), 1, 5, true);
				Obstacle(new float3(6, 1, 10), new float3(0.2f));
				await Compute();
				Assert.IsFalse(_exec.Valid.Value);
				var table = _exec.Reachability.Value;
				Assert.AreEqual(1, table.Get<int>("reachableExits", 0));
				Assert.IsTrue(table.Get<bool>("reachable", 1));
				Assert.IsFalse(table.Get<bool>("reachable", 2));
				Assert.IsFalse(table.Get<bool>("fromOrigin", 3));
				Assert.IsFalse(table.Get<bool>("reachable", 4));
				_node.RequiredExits = 1;
				await Compute();
				Assert.IsTrue(_exec.Valid.Value);
			});
		}

		[UnityTest]
		public IEnumerator MismatchedVertexCoordinatesRejectNetwork()
		{
			return UniTask.ToCoroutine(async () =>
			{
				_node.RequiredExits = 1;
				Edge(default, new float3(0, 0, 5), 0, 1, false);
				Edge(new float3(0, 1, 5), new float3(0, 1, 10), 1, 2, true);
				try
				{
					await Compute();
					Assert.Fail("Inconsistent vertex was accepted.");
				}
				catch (ArgumentException exception)
				{
					StringAssert.Contains("vertex 1", exception.Message);
				}
				_node.JoinTolerance = 1;
				await Compute();
				Assert.IsTrue(_exec.Valid.Value);
			});
		}

		[UnityTest]
		public IEnumerator MultipleRouteSourcesGiveTheSameReportWithOneAndFourWorkers()
		{
			return UniTask.ToCoroutine(async () =>
			{
				int workers = PcgWorkerScheduler.MaxConcurrency;
				int hash = 0;
				try
				{
					foreach (int count in new[] { 1, 4 })
					{
						PcgWorkerScheduler.Configure(count);
						var data = new PcgGraphData();
						var first = new SplineNode { NodeId = data.NextNodeId++ };
						var second = new SplineNode { NodeId = data.NextNodeId++ };
						var check = new CheckRouteEnvelopeNode { NodeId = data.NextNodeId++, MaxGrade = 0.1f };
						first.Splines.Add(Line(default, new float3(0, 0, 8)));
						second.Splines.Add(Line(default, new float3(0, 4, 8)));
						data.Nodes.Add(first);
						data.Nodes.Add(second);
						data.Nodes.Add(check);
						PcgGraphUpgrade.StampCurrent(data, PcgGraphUpgradeRegistry.Default);
						var graph = new PcgExecGraph();
						graph.Bind(data, Guid.NewGuid().ToString("N"), new PcgNodeAddress(), PcgExecGraphBindOptions.Authoring);
						try
						{
							var target = (CheckRouteEnvelopeNodeExecutor)graph.GetExecutor(check);
							var input = target.GetInputPort(nameof(check.Routes));
							Assert.IsTrue(graph.Connect(graph.GetExecutor(first).GetOutputPort(nameof(first.Results)), input));
							Assert.IsTrue(graph.Connect(graph.GetExecutor(second).GetOutputPort(nameof(second.Results)), input));
							await PcgComputeSystem.ResolveAsync(target);
							Assert.AreEqual(2, target.Clear.Collection.Count);
							Assert.AreEqual(2, target.Blocked.Collection.Count);
							Assert.AreEqual(1, target.Clear.Value.Count);
							Assert.AreEqual(1, ((PcgSplineSet)target.Blocked.Collection.Elements[1].Data).Count);
							Assert.AreEqual(1, target.Contacts.Value.Attributes.Get<int>("routeIndex", 0));
							int actual = target.Reachability.Value.GetContentHash();
							if (count == 1)
							{
								hash = actual;
							}
							Assert.AreEqual(hash, actual);
						}
						finally
						{
							foreach (var executor in graph.Executors)
							{
								executor.ReleaseOutputs();
							}
						}
					}
				}
				finally
				{
					PcgWorkerScheduler.Configure(workers);
				}
			});
		}

		[UnityTest]
		public IEnumerator ErrorAndCancellationPreserveLastReport()
		{
			return UniTask.ToCoroutine(async () =>
			{
				_node.Routes.Add(Line(default, new float3(0, 0, 8)));
				_node.Routes.Attributes.Set("lane", 0, 7);
				await Compute();
				var report = _exec.Reachability.Value;
				Assert.IsTrue(_exec.Blocked.Value.Attributes.HasColumn("lane"));
				_node.RequiredExits = 1;
				try
				{
					await Compute();
					Assert.Fail("Missing endpoint IDs must fail.");
				}
				catch (ArgumentException exception)
				{
					StringAssert.Contains("Routes element 0, row 0", exception.Message);
				}
				try
				{
					await _exec.ComputeAsync(new CancellationToken(true));
					Assert.Fail("Cancelled check was published.");
				}
				catch (OperationCanceledException)
				{
					Assert.AreSame(report, _exec.Reachability.Value);
				}
			});
		}

		[UnityTest]
		public IEnumerator AmbiguousIntervalsStayBlockedUntilResolved()
		{
			return UniTask.ToCoroutine(async () =>
			{
				_node.Routes.Add(Line(default, new float3(0, 0, 10)));
				Obstacle(new float3(1.14f, 1, 5), new float3(0.1f));
				_node.Precision = 0.2f;
				await Compute();
				Assert.IsFalse(_exec.Valid.Value);
				Assert.AreEqual("Unresolved", _exec.Reachability.Value.GetManaged<string>("reason", 0));
				_node.Precision = 0.001f;
				await Compute();
				Assert.IsTrue(_exec.Valid.Value);
			});
		}
	}
}

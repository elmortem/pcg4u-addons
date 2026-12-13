using System;
using System.Collections;
using System.Linq;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using PCG.Exec;
using PCG.GraphModel;
using PCG.Splines;
using PCG.Splines.Tools;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Splines;
using UnityEngine.TestTools;

namespace PCG.Geometry.Examples.Tests
{
	public sealed class StreetGraphTests
	{
		[UnityTest]
		public IEnumerator EditingAStreetAndShrinkingTheCityReplacesTheOutputs()
		{
			return UniTask.ToCoroutine(async () =>
			{
				var graph = new PcgExecGraph();
				graph.Bind(new PcgGraphData(), Guid.NewGuid().ToString());
				var outer = Add<SplineNode>();
				outer.Splines.Add(Square(0, 370));
				var grid = Add<DistrictGridNode>();
				grid.HubRadius = 0;
				grid.Rules.Add(new DistrictRule { Zone = DistrictZone.Ground, Probability = 1, Models = new[] { 0 } });
				grid.Rules.Add(new DistrictRule { Zone = DistrictZone.Block, Probability = 1, Models = new[] { 1 } });
				var district = Add<SplineNode>();
				district.Splines.Add(Square(240, 95));
				var roads = Add<SplineNode>();
				roads.Splines.Add(new Spline(new float3[]
				{
					new(100, 0, 240), new(240, 0, 240), new(360, 0, 240)
				}, TangentMode.AutoSmooth, false));
				var network = Add<StreetNetworkNode>();
				network.TileModel = 1;
				network.GroundModel = 0;
				network.StreetModel = 2;
				network.Buildings.Add(3);
				network.Cars.Add(4);
				var output = Add<GeometryOutputNode>();
				output.DataOnly = true;
				Connect(outer, "Results", grid, "Boundary");
				Connect(grid, "Results", network, "Existing");
				Connect(grid, "Lanes", network, "ExistingLanes");
				Connect(district, "Results", network, "Boundary");
				Connect(roads, "Results", network, "Centerlines");
				Connect(network, "Geometry", output, "Geometry");
				var run = (StreetNetworkNodeExecutor)graph.GetExecutor(network);
				var mesh = (GeometryOutputNodeExecutor)graph.GetExecutor(output);
				try
				{
					await PcgComputeSystem.ResolveAsync(mesh);
					Assert.Greater(run.Lots.Value.Count, 0);
					Assert.AreEqual(1, run.Lanes.Value.Count);
					Assert.IsNotEmpty(mesh.Results.Value);
					float before = MaxZ();
					Edit(roads, spline =>
					{
						var knot = spline[1];
						knot.Position.z += 19;
						spline[1] = knot;
					});
					await PcgComputeSystem.ResolveAsync(mesh);
					Assert.Greater(MaxZ(), before + 18);
					grid.Origin = new Vector2(-18, 11);
					graph.GetExecutor(grid).OnParametersChanged();
					await PcgComputeSystem.ResolveAsync(mesh);
					Assert.Greater(MaxZ(), before + 29);
					Edit(outer, spline =>
					{
						for (int i = 0; i < spline.Count; i++)
						{
							var knot = spline[i];
							knot.Position *= .32f;
							spline[i] = knot;
						}
					});
					await PcgComputeSystem.ResolveAsync(mesh);
					Assert.AreEqual(0, run.Lots.Value.Count);
					Assert.AreEqual(0, run.Lanes.Value.Count);
					Assert.AreEqual(0, run.Geometry.Value.Count);
					Assert.IsEmpty(mesh.Results.Value);
					Assert.IsTrue(Enumerable.Range(0, run.Results.Value.Count).All(i => run.Results.Value.Attributes.Get<int>("model", i) < 2));
				}
				finally
				{
					foreach (var executor in graph.Executors)
					{
						executor.ReleaseOutputs();
					}
				}

				float MaxZ()
				{
					return run.Lanes.Value[0].Max(knot => knot.Position.z);
				}

				T Add<T>() where T : PcgNode
				{
					return (T)graph.AddNode(typeof(T), Vector2.zero);
				}

				void Connect(PcgNode from, string source, PcgNode to, string target)
				{
					Assert.IsTrue(graph.Connect(graph.GetExecutor(from).GetOutputPort(source),
						graph.GetExecutor(to).GetInputPort(target)));
				}

				void Edit(SplineNode node, Action<Spline> change)
				{
					var executor = (SplineNodeExecutor)graph.GetExecutor(node);
					var go = new GameObject("Network test") { hideFlags = HideFlags.HideAndDontSave };
					var container = go.AddComponent<SplineContainer>();
					var marker = go.AddComponent<PcgSplineEditContainer>();
					marker.Container = container;
					marker.GraphId = graph.GraphId;
					marker.AddressKey = executor.Address.ToKey();
					executor.PopulateContainer(container);
					executor.SetEditContainer(container);
					var session = SplineEditSessions.Begin(executor, marker, container);
					try
					{
						change(container.Spline);
					}
					finally
					{
						SplineEditSessions.Stop(session);
					}
				}
			});
		}

		private static Spline Square(float center, float half)
		{
			float min = center - half;
			float max = center + half;
			return new Spline(new float3[]
			{
				new(min, 0, min), new(max, 0, min), new(max, 0, max), new(min, 0, max)
			}, TangentMode.Linear, true);
		}
	}
}

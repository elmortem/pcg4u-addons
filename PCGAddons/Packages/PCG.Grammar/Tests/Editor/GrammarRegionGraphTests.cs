using System.Collections;
using System.Threading;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using PCG.Exec;
using PCG.Geometry;
using PCG.Grammar.Editors;
using PCG.GraphModel;
using PCG.Polygons;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.TestTools;

namespace PCG.Grammar.Tests
{
	public sealed class GrammarRegionGraphTests
	{
		private static RegionSet Rectangle()
		{
			var polygon = GrammarSkeletonTests.Region(0, 0, 8, 0, 8, 4, 0, 4);
			polygon.SetEdge("frontage", 1, true);
			var regions = new RegionSet { PlaneY = 2 };
			regions.AddRegion(polygon);
			regions.Attributes.Set("parcel", 0, 42);
			return regions;
		}

		[Test]
		public void MiterClearanceRejectsOnlyShortEdgesAndPreservesHoleWinding()
		{
			var regions = Rectangle();
			regions.Regions[0].Holes.Add(GrammarSkeletonTests.Region(1, 1, 6, 1, 6, 2, 1, 2).Outer);
			var region = GrammarRegion.Collect(new[] { regions }, default)[0];
			var layout = new GrammarContourLayout(region, 3, 1, 1.5f, 0, true, true, default);
			Assert.AreEqual(6, layout.Segments.Count);
			Assert.AreEqual(8, layout.Corners.Count);
			Assert.AreEqual(2, layout.Incomplete.Count);
			Assert.IsTrue(layout.Incomplete.Attributes.Get<bool>("isHole", 0));
			Assert.AreEqual(-90, layout.Corners.Attributes.Get<float>("turnStart", 4), 0.001f);
			Assert.AreEqual(90, layout.Corners.Attributes.Get<float>("turnStart", 0), 0.001f);
			Assert.AreEqual(5, layout.Corners[0].Position.y);
			Assert.AreEqual(0.75, layout.Corners.Attributes.Get<float>("clearanceStart", 0), 0.001f);
			Assert.AreEqual(6.5, 2 * layout.Segments.Attributes.Get<float3>("boundsExtents", 0).x, 0.001f);
			Assert.AreEqual(-1, layout.Segments.Attributes.Get<float3>("outward", 0).z, 0.001f);
			Assert.AreEqual(1, layout.Segments.Attributes.Get<float3>("outward", 4).z, 0.001f);
		}

		[UnityTest]
		public IEnumerator RegionFeedsModulesAndGeometryThroughRegularPorts()
		{
			return UniTask.ToCoroutine(async () =>
			{
				var graph = new PcgExecGraph();
				graph.Bind(new PcgGraphData(), "grammar-regions");
				try
				{
					var edges = Add<RegionEdgesToSegmentsNode>();
					edges.Regions = Rectangle();
					edges.CornerClearance = 0.5f;
					var fit = Add<SubdivideSegmentNode>();
					var roof = Add<RoofMeshNode>();
					roof.Regions = edges.Regions;
					roof.Slope = 45;
					roof.Height = 5;
					var output = Add<GeometryOutputNode>();
					output.DataOnly = true;
					Assert.IsTrue(graph.Connect(graph.GetExecutor(edges).GetOutputPort("Results"),
						graph.GetExecutor(fit).GetInputPort("Segments")));
					Assert.IsTrue(graph.Connect(graph.GetExecutor(roof).GetOutputPort("Geometry"),
						graph.GetExecutor(output).GetInputPort("Geometry")));
					foreach (var node in graph.Data.Nodes)
					{
						await graph.GetExecutor(node).ComputeAsync(CancellationToken.None);
					}
					var contour = (RegionEdgesToSegmentsNodeExecutor)graph.GetExecutor(edges);
					Assert.AreEqual(4, contour.Results.Value.Count);
					Assert.AreEqual(4, contour.Corners.Value.Count);
					Assert.AreEqual(3, contour.Corners.Value.Attributes.Get<int>("prevSegment", 0));
					Assert.AreEqual(0, contour.Corners.Value.Attributes.Get<int>("nextSegment", 3));
					var modules = (SubdivideSegmentNodeExecutor)graph.GetExecutor(fit);
					Assert.AreEqual(20, modules.Results.Value.Count);
					Assert.AreEqual(0, modules.Incomplete.Value.Count);
					Assert.IsTrue(modules.Results.Value.Attributes.Get<bool>("frontage", 7));
					Assert.AreEqual(42, modules.Results.Value.Attributes.Get<int>("parcel", 19));
					var surface = (RoofMeshNodeExecutor)graph.GetExecutor(roof);
					Assert.AreEqual(1, surface.Ridges.Value.Count);
					Assert.AreEqual(4, surface.Eaves.Value.Count);
					Assert.AreEqual(4, surface.Joins.Value.Count);
					Assert.AreEqual(4, surface.Slots.Value.Count);
					Assert.AreEqual(9, surface.Ridges.Value[0].Position.y, 0.001f);
					Assert.AreEqual(2, surface.Ridges.Value.Attributes.Get<float3>("boundsExtents", 0).x, 0.001f);
					Assert.IsTrue(surface.Eaves.Value.Attributes.Get<bool>("frontage", 1));
					Assert.AreEqual(42, surface.Slots.Value.Attributes.Get<int>("parcel", 0));
					var meshes = ((GeometryOutputNodeExecutor)graph.GetExecutor(output)).Results.Value;
					Assert.AreEqual(1, meshes.Count);
					Assert.AreEqual(surface.Geometry.Value.Count * 3, meshes[0].Triangles.Length);
				}
				finally
				{
					foreach (var executor in graph.Executors)
					{
						executor.ReleaseOutputs();
					}
				}

				T Add<T>() where T : PcgNode
				{
					return (T)graph.AddNode(typeof(T), Vector2.zero);
				}
			});
		}
	}
}

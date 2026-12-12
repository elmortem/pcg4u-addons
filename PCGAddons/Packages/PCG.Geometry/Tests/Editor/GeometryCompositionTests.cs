using System.Collections;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using PCG.Exec;
using PCG.GraphModel;
using PCG.Instances;
using UnityEngine;
using UnityEngine.TestTools;

namespace PCG.Geometry.Tests
{
	public sealed class GeometryCompositionTests
	{
		[UnityTest]
		public IEnumerator OrderedPanelCentersCarryAnArcProfileIntoAnEditableMesh()
		{
			return UniTask.ToCoroutine(async () =>
			{
				var graph = new PcgExecGraph();
				graph.Bind(new PcgGraphData(), "geometry-point-path");
				try
				{
					var outline = (GeometrySectionNode)graph.AddNode(typeof(GeometrySectionNode), Vector2.zero);
					outline.Scale = new Vector2(3, 1);
					var sheet = (CutProfileNode)graph.AddNode(typeof(CutProfileNode), Vector2.zero);
					sheet.Depth = 0;
					var grid = (PanelGridNode)graph.AddNode(typeof(PanelGridNode), Vector2.zero);
					grid.GridOrigin = new Vector2(-1.5f, -0.5f);
					var arc = (ArcProfileNode)graph.AddNode(typeof(ArcProfileNode), Vector2.zero);
					arc.Sweep = 360;
					arc.Radii = Vector2.one * 0.1f;
					arc.Segments = 8;
					var sweep = graph.AddNode(typeof(SweepPointPathNode), Vector2.zero);
					Connect(outline, "Profile", sheet, "Profile");
					Connect(sheet, "Geometry", grid, "Source");
					Connect(arc, "Profile", sweep, "Profile");
					Connect(grid, "Centers", sweep, "Path");
					foreach (var node in graph.Data.Nodes)
					{
						var executor = graph.GetExecutor(node);
						Assert.IsFalse(executor is IInstancesNode);
						await executor.ComputeAsync(CancellationToken.None);
					}
					var mesh = ((SweepPointPathNodeExecutor)graph.GetExecutor(sweep)).Geometry.Value;
					Assert.AreEqual(44, mesh.Count);
					Assert.AreEqual(0.08 * System.Math.Sin(System.Math.PI / 4), ProfileGeometryTests.ClosedVolume(mesh), 1e-5);
				}
				finally
				{
					foreach (var executor in graph.Executors)
					{
						executor.ReleaseOutputs();
					}
				}

				void Connect(PcgNode from, string source, PcgNode to, string target)
				{
					Assert.IsTrue(graph.Connect(graph.GetExecutor(from).GetOutputPort(source),
						graph.GetExecutor(to).GetInputPort(target)), $"Cannot connect {source} to {target}.");
				}
			});
		}

		[UnityTest]
		public IEnumerator OpeningsProjectionSplitAndPanelAttachmentsProduceDataInsideOneGraph()
		{
			return UniTask.ToCoroutine(async () =>
			{
				var graph = new PcgExecGraph();
				graph.Bind(new PcgGraphData(), "geometry-composition");
				try
				{
					var outline = Add<GeometrySectionNode>();
					outline.Scale = new Vector2(8, 6);
					var a = Add<ArcProfileNode>();
					var b = Add<ArcProfileNode>();
					a.Center = new Vector2(-2, 0);
					b.Center = new Vector2(2, 0);
					a.Extension = b.Extension = Vector2.down;
					a.Segments = b.Segments = 6;
					var cut = Add<CutProfileNode>();
					var support = Add<ExtrudeProfileNode>();
					support.Depth = 1;
					var conform = Add<ConformGeometryNode>();
					conform.Origin = Vector3.back * (cut.Depth * 0.5f);
					var split = Add<SplitGeometryNode>();
					var select = Add<SelectGeometryFacesNode>();
					select.Surface = (int)GeometrySurface.Cap;
					select.Direction = Vector3.forward;
					select.MaxAngle = 1;
					var panels = Add<PanelGridNode>();
					panels.CellSize = new Vector2(4, 6);
					panels.GridOrigin = new Vector2(0, -3);
					panels.Gap = 0;
					var detail = Add<TransformGeometryNode>();
					detail.Scale = Vector3.one * 0.01f;
					var attach = Add<AttachGeometryNode>();
					attach.PointId = "panelId";
					var merge = Add<MergeGeometryNode>();
					var output = Add<GeometryOutputNode>();
					output.DataOnly = true;

					Connect(outline, "Profile", cut, "Profile");
					Connect(a, "Profile", cut, "Cutters");
					Connect(b, "Profile", cut, "Cutters");
					Connect(outline, "Profile", support, "Profile");
					Connect(cut, "Geometry", conform, "Source");
					Connect(support, "Geometry", conform, "Target");
					Connect(conform, "Geometry", split, "Source");
					Connect(split, "Geometry", select, "Source");
					Connect(select, "Geometry", panels, "Source");
					Connect(cut, "Removed", detail, "Source");
					Connect(detail, "Geometry", attach, "Source");
					Connect(panels, "Centers", attach, "Points");
					Connect(split, "Geometry", merge, "Sources");
					Connect(split, "Remainder", merge, "Sources");
					Connect(panels, "Geometry", merge, "Sources");
					Connect(attach, "Geometry", merge, "Sources");
					Connect(merge, "Geometry", output, "Geometry");

					foreach (var node in graph.Data.Nodes)
					{
						var executor = graph.GetExecutor(node);
						Assert.AreEqual(node == output, executor is IInstancesNode);
						await executor.ComputeAsync(CancellationToken.None);
					}

					var removed = ((CutProfileNodeExecutor)graph.GetExecutor(cut)).Removed.Value;
					Assert.AreEqual(2 * (2 + 3 * 0.5f) * cut.Depth, ProfileGeometryTests.ClosedVolume(removed), 1e-4);
					var sheet = ((ConformGeometryNodeExecutor)graph.GetExecutor(conform)).Geometry.Value;
					Assert.AreEqual(0.5f, sheet.Vertices.Min(p => p.z), 1e-5);
					var pieces = (SplitGeometryNodeExecutor)graph.GetExecutor(split);
					Assert.Greater(pieces.Geometry.Value.Count, 0);
					Assert.Greater(pieces.Remainder.Value.Count, 0);
					var centers = ((PanelGridNodeExecutor)graph.GetExecutor(panels)).Centers.Value;
					Assert.AreEqual(1, centers.Count);
					Assert.AreEqual(20.5f, centers.Attributes.GetColumn<float>("panelArea").Values[0], 1e-4f);
					var copies = ((AttachGeometryNodeExecutor)graph.GetExecutor(attach)).Geometry.Value;
					Assert.AreEqual(centers.Count * removed.Count, copies.Count);
					CollectionAssert.AreEquivalent(centers.Attributes.GetColumn<int>("panelId").Values,
						copies.Attributes.GetColumn<int>("sourcePoint").Values.Distinct());
					var combined = ((MergeGeometryNodeExecutor)graph.GetExecutor(merge)).Geometry.Value;
					var result = ((GeometryOutputNodeExecutor)graph.GetExecutor(output)).Results.Value;
					Assert.AreEqual(1, result.Count);
					Assert.AreEqual(combined.Count * 3, result[0].Triangles.Length);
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

				void Connect(PcgNode from, string source, PcgNode to, string target)
				{
					Assert.IsTrue(graph.Connect(graph.GetExecutor(from).GetOutputPort(source),
						graph.GetExecutor(to).GetInputPort(target)), $"Cannot connect {source} to {target}.");
				}
			});
		}
	}
}

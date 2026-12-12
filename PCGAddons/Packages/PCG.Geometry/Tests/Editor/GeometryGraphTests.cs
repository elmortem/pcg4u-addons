using System.Collections;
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
	public sealed class GeometryGraphTests
	{
		[UnityTest]
		public IEnumerator MeshPortsComposeWithoutIntermediateInstances()
		{
			return UniTask.ToCoroutine(async () =>
			{
				var graph = new PcgExecGraph();
				graph.Bind(new PcgGraphData(), "geometry-test");
				var first = Add<GeometrySectionNode>();
				var last = Add<GeometrySectionNode>();
				last.Station = 2f;
				var loft = Add<LoftSectionsNode>();
				var extrude = Add<ExtrudeProfileNode>();
				var revolve = Add<RevolveProfileNode>();
				revolve.RadiusOffset = 2f;
				var transform = Add<TransformGeometryNode>();
				transform.Position = Vector3.right;
				var merge = Add<MergeGeometryNode>();
				var output = Add<GeometryOutputNode>();
				output.Collider = true;
				Connect(first, "Section", loft, "Sections");
				Connect(last, "Section", loft, "Sections");
				Connect(first, "Profile", extrude, "Profile");
				Connect(first, "Profile", revolve, "Profile");
				Connect(extrude, "Geometry", transform, "Source");
				Connect(transform, "Geometry", merge, "Sources");
				Connect(loft, "Geometry", merge, "Sources");
				Connect(revolve, "Geometry", merge, "Sources");
				Connect(merge, "Geometry", output, "Geometry");

				try
				{
					foreach (var node in graph.Data.Nodes)
					{
						var executor = graph.GetExecutor(node);
						Assert.AreEqual(node == output, executor is IInstancesNode);
						await executor.ComputeAsync(CancellationToken.None);
					}
					var result = (GeometryOutputNodeExecutor)graph.GetExecutor(output);
					var meshes = result.Results.Value;
					Assert.AreEqual(1, meshes.Count);
					Assert.IsTrue(meshes[0].Collider);
					Assert.AreEqual((12 + 12 + 32 * 8) * 3, meshes[0].Triangles.Length);
					output.Enabled = false;
					await result.ComputeAsync(CancellationToken.None);
					Assert.IsEmpty(result.Results.Value);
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

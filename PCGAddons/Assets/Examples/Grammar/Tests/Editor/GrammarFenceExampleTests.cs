using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using PCG.Exec;
using PCG.Geometry;
using PCG.Grammar.Editors;
using PCG.GraphModel;
using PCG.Instances;
using PCG.Points;
using PCG.SubGraphs;
using PCG.Values;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace PCG.Grammar.Examples.Tests
{
	public sealed class GrammarFenceExampleTests
	{
		private const string AssetPath = "Assets/Examples/Grammar/GrammarFence.asset";

		[UnityTest]
		public IEnumerator SavedGraphRebuildsDeterministicallyAndRespondsToDimensions()
		{
			return UniTask.ToCoroutine(async () =>
			{
				int original = await Evaluate(null, 112);
				int wider = await Evaluate(new Vector2(10.6f, 5.2f), 128);
				Assert.AreNotEqual(original, wider);
				Assert.AreEqual(original, await Evaluate(null, 112));
			});
		}

		private static async UniTask<int> Evaluate(Vector2? dimensions, int expectedModules)
		{
			var asset = AssetDatabase.LoadAssetAtPath<PcgSubGraph>(AssetPath);
			Assert.IsNotNull(asset, AssetPath);
			var copy = Object.Instantiate(asset);
			var graph = new PcgExecGraph { Host = copy };
			try
			{
				var data = copy.GraphData;
				var size = (Vector2Value)data.Variables.Single(variable => variable.Id == "Dimensions").Default;
				Assert.AreEqual(new Vector2(8.8f, 5.2f), size.Value);
				if (dimensions.HasValue)
				{
					size.Value = dimensions.Value;
				}
				Assert.IsTrue(data.Nodes.All(node => node != null), "Missing node or assembly.");
				int edgeCount = data.Edges.Count;
				graph.Bind(data, "grammar-fence-example");
				Assert.AreEqual(edgeCount, data.Edges.Count, "Binding dropped serialized connections.");
				var outputs = new Dictionary<string, object>();
				foreach (var node in data.Nodes)
				{
					var executor = graph.GetExecutor(node);
					Assert.IsNotNull(executor, node.GetType().FullName);
					if (node is GeometryOutputNode output)
					{
						Assert.IsTrue(output.DataOnly, "The example must not spawn objects during evaluation.");
					}
					if (executor is RegionEdgesToSegmentsNodeExecutor contour)
					{
						await PcgComputeSystem.ResolveAsync(contour);
						Assert.AreEqual(4, contour.Corners.Value.Count, contour.NodeInfo);
						Assert.AreEqual(4, contour.Results.Value.Count, contour.NodeInfo);
						Assert.AreEqual(0, contour.Incomplete.Value.Count, contour.NodeInfo);
					}
					if (executor is SubGraphOutputNodeExecutor boundary)
					{
						await PcgComputeSystem.ResolveAsync(boundary);
						object resolved = boundary.GetResolvedValue();
						Assert.IsTrue(boundary.Data.GetValueType().IsInstanceOfType(resolved), boundary.Data.Name);
						outputs.Add(boundary.Data.Name, resolved);
					}
				}

				var modules = (PcgPointCloud)outputs["Modules"];
				var gate = (PcgPointCloud)outputs["Gate"];
				var incomplete = (PcgPointCloud)outputs["Incomplete"];
				var geometry = (GeometryMesh)outputs["Geometry"];
				var model = (List<MeshInstanceData>)outputs["Model"];
				Assert.AreEqual(0, incomplete.Count, "An edge could not be filled.");
				Assert.AreEqual(expectedModules, modules.Count);
				Assert.AreEqual(1, gate.Count);
				Assert.IsTrue(gate.Attributes.Get<bool>("frontage", 0));
				Assert.AreEqual(1, gate.Attributes.Get<int>("symbol", 0));
				Assert.AreEqual(1.2f, gate.Attributes.Get<float>("moduleLength", 0), 1e-5f);
				var lengths = new double[4];
				for (int i = 0; i < modules.Count; i++)
				{
					lengths[modules.Attributes.Get<int>("edgeIndex", i)] += modules.Attributes.Get<float>("moduleLength", i);
				}
				for (int i = 0; i < lengths.Length; i++)
				{
					float length = (i % 2 == 0 ? size.Value.x : size.Value.y) - 0.4f;
					Assert.AreEqual(length, lengths[i], 0.001, $"Coverage on edge {i}");
				}
				Assert.Greater(geometry.Count, 0);
				Assert.AreEqual(geometry.Count, geometry.Attributes.Count);
				Assert.IsTrue(model.All(part => part.Material != null));
				Assert.AreEqual(geometry.Count * 3, model.Sum(part => part.Triangles.Length));
				TestContext.WriteLine($"Dimensions {size.Value}, modules {modules.Count}, triangles {geometry.Count}, meshes {model.Count}.");
				return geometry.GetContentHash();
			}
			finally
			{
				foreach (var executor in graph.Executors)
				{
					executor.ReleaseOutputs();
				}
				Object.DestroyImmediate(copy);
			}
		}
	}
}

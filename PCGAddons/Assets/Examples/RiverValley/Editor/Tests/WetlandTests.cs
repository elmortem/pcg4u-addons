using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using PCG.Exec;
using PCG.GraphModel;
using PCG.Instances;
using PCG.SubGraphs;
using PCG.Values;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace PCG.Geometry.Examples.Tests
{
	public sealed class WetlandTests
	{
		[UnityTest]
		public IEnumerator ReedUsesOneSurface()
		{
			return Verify("Reed", 10, 1900, 1800);
		}

		[UnityTest]
		public IEnumerator GrassPatchUsesOneSurface()
		{
			return Verify("GrassPatch", 9, 1300, 800);
		}

		[UnityTest]
		public IEnumerator BrambleUsesOneSurface()
		{
			return Verify("Bramble", 16, 19000, 11000);
		}

		private static IEnumerator Verify(string name, int modelPort, int maxVertices, int maxTriangles)
		{
			return UniTask.ToCoroutine(async () =>
			{
				var original = AssetDatabase.LoadAssetAtPath<PcgSubGraph>($"Assets/Examples/RiverValley/Graphs/{name}.asset");
				var asset = Object.Instantiate(original);
				try
				{
					var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/Examples/RiverValley/Materials/Wetland.mat");
					Assert.IsTrue(material.enableInstancing);
					Assert.IsTrue(material.IsKeywordEnabled("_NORMALMAP"));
					Assert.IsTrue(material.IsKeywordEnabled("_ALPHATEST_ON"));
					Assert.IsTrue(material.IsKeywordEnabled("_DOUBLESIDED_ON"));
					var data = asset.GraphData;
					var output = data.Nodes.OfType<GeometryOutputNode>().Single();
					Assert.AreSame(material, output.Material);
					Assert.IsEmpty(output.ExtraMaterials);
					Assert.AreEqual(modelPort, data.Nodes.OfType<SubGraphOutputNode>().Single(v => v.Name == "Model").NodeId);
					Assert.AreEqual(modelPort + 1, data.Nodes.OfType<SubGraphOutputNode>().Single(v => v.Name == "Geometry").NodeId);
					var mesh = await Evaluate(asset, material);
					Assert.That(mesh.Vertices.Length, Is.InRange(1, maxVertices));
					Assert.That(mesh.Count, Is.InRange(1, maxTriangles));
					Assert.IsTrue(mesh.Attributes.GetColumn<int>(GeometryMesh.Surface).Values.All(tag => tag == 0));
					Assert.IsTrue(mesh.Uvs.All(u => u.x > 0 && u.x < 1 && u.y > 0 && u.y < 1));

					var scale = (FloatValue)data.Variables.Single(v => v.Id == "Scale").Default;
					scale.Value = .75f;
					var scaled = await Evaluate(asset, material);
					Assert.AreNotEqual(mesh.GetContentHash(), scaled.GetContentHash());
					Assert.AreEqual(mesh.Count, scaled.Count);
					if (name != "Bramble")
					{
						var density = (IntValue)data.Variables.Single(v => v.Id == "Density").Default;
						density.Value /= 2;
						Assert.Less((await Evaluate(asset, material)).Count, mesh.Count);
					}
				}
				finally
				{
					Object.DestroyImmediate(asset);
				}
			});
		}

		private static async UniTask<GeometryMesh> Evaluate(PcgSubGraph asset, Material material)
		{
			var graph = new PcgExecGraph { Host = asset };
			var data = asset.GraphData;
			int edges = data.Edges.Count;
			graph.Bind(data, "wetland-tests-" + asset.name);
			try
			{
				Assert.AreEqual(edges, data.Edges.Count);
				var outputs = new Dictionary<string, object>();
				foreach (var node in data.Nodes)
				{
					var executor = graph.GetExecutor(node);
					await executor.ComputeAsync(CancellationToken.None);
					if (executor is SubGraphOutputNodeExecutor boundary)
					{
						outputs.Add(boundary.Data.Name, boundary.GetResolvedValue());
					}
				}
				var model = ((List<MeshInstanceData>)outputs["Model"]).Single();
				var sections = typeof(MeshInstanceData).GetField("Sections")?.GetValue(model) as System.Array;
				Assert.LessOrEqual(sections?.Length ?? 0, 1);
				Assert.AreSame(material, model.Material);
				var mesh = (GeometryMesh)outputs["Geometry"];
				Assert.AreEqual(mesh.Count * 3, model.Triangles.Length);
				return mesh;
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
}

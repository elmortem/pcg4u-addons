using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using PCG.CreatePoints;
using PCG.Exec;
using PCG.GraphModel;
using PCG.Instances;
using PCG.Modes;
using PCG.SubGraphs;
using PCG.Values;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace PCG.Geometry.Examples.Tests
{
	public sealed class GeometryModelOnPointsTests
	{
		private const float SwitchHeight = 0.35f;
		private const float CullHeight = 0.05f;

		[UnityTest]
		public IEnumerator GeometrySubGraphsPlaceShareRebuildAndClearModels()
		{
			var modelType = typeof(MeshInstanceData).Assembly.GetType("PCG.Instances.ModelOnPointsNode");
			if (modelType == null && typeof(MeshInstanceData).GetField("Sections") == null)
			{
				Assert.Ignore("PCG4U 1.4.x has no Model On Points or mesh sections. Run this integration test with the v2 core.");
			}
			Assert.IsNotNull(modelType, "Model On Points is missing from this core.");
			return UniTask.ToCoroutine(async () =>
			{
				var previousScene = SceneManager.GetActiveScene();
				var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
				var copies = new List<PcgSubGraph>();
				var graph = new PcgExecGraph();
				MeshInstanceMaker maker = null;
				bool cacheEnabled = PCG.ValueCacheEnabled;
				try
				{
					PCG.ValueCacheEnabled = false;
					Assert.IsTrue(SceneManager.SetActiveScene(scene));
					var owner = new GameObject("Geometry placement test");
					owner.SetActive(false);
					maker = owner.AddComponent<MeshInstanceMaker>();
					maker.Parent = owner.transform;
					var component = owner.AddComponent<PcgComponent>();
					component.InstanceMakerComponents = new Component[] { maker };
					owner.SetActive(true);

					var detailed = LoadCopy("FacetedColumn", copies);
					var distant = LoadCopy("Moulding", copies);
					var collision = LoadCopy("HollowVessel", copies);
					var detailMaterials = Materials(detailed, "Base", "Cladding");
					var distantMaterials = Materials(distant, "Finish", "Ends");
					var result = BuildGraph(graph, component, modelType, detailed, distant, collision);
					Assert.IsTrue(await result.GenerateAsync());
					var first = CheckPlacement(graph, maker, detailMaterials, distantMaterials);
					var roots = maker.Items.Single().Objects.ToArray();
					int originalProxyVertices = first[2].vertexCount;

					Assert.IsTrue(await result.GenerateAsync());
					CollectionAssert.AreEqual(roots, maker.Items.Single().Objects);
					CollectionAssert.AreEqual(first, CheckPlacement(graph, maker, detailMaterials, distantMaterials));

					var proxy = (SubGraphNodeExecutor)graph.GetExecutor(4);
					var segments = (IntValue)proxy.Data.VariableValues.Single(item => item.Id == "Segments").Value;
					Assert.Greater(segments.Value, 8);
					segments.Value = 8;
					proxy.OnParametersChanged();
					Assert.IsTrue(await result.GenerateAsync());
					Assert.IsTrue(roots.All(root => root == null));
					Assert.IsTrue(first.All(mesh => mesh == null));
					var rebuilt = CheckPlacement(graph, maker, detailMaterials, distantMaterials);
					Assert.Less(rebuilt[2].vertexCount, originalProxyVertices);
					roots = maker.Items.Single().Objects.ToArray();

					result.Clear();
					await UniTask.WaitUntil(() => !result.Processing);
					Assert.IsEmpty(maker.Items);
					Assert.IsEmpty(component.GeneratedVersions);
					Assert.AreEqual(0, owner.transform.childCount);
					Assert.IsTrue(roots.All(root => root == null));
					Assert.IsTrue(rebuilt.All(mesh => mesh == null));
				}
				finally
				{
					try
					{
						if (maker != null)
						{
							foreach (var item in maker.Items.ToArray())
							{
								await maker.Remove(item.OwnerKey);
							}
						}
						ReleaseOutputs(graph);
					}
					finally
					{
						PCG.ValueCacheEnabled = cacheEnabled;
						foreach (var copy in copies)
						{
							UnityEngine.Object.DestroyImmediate(copy);
						}
						SceneManager.SetActiveScene(previousScene);
						EditorSceneManager.CloseScene(scene, true);
					}
				}
			});
		}

		private static PcgSubGraph LoadCopy(string name, List<PcgSubGraph> copies)
		{
			var original = AssetDatabase.LoadAssetAtPath<PcgSubGraph>($"Assets/Examples/Geometry/Graphs/{name}.asset");
			Assert.IsNotNull(original, name);
			var copy = UnityEngine.Object.Instantiate(original);
			copies.Add(copy);
			Assert.AreNotSame(original.GraphData, copy.GraphData);
			Assert.IsTrue(copy.GraphData.Nodes.OfType<GeometryOutputNode>().Single().DataOnly, name);
			return copy;
		}

		private static Material[] Materials(PcgSubGraph graph, params string[] ids)
		{
			var materials = ids.Select(id => ((MaterialValue)graph.GraphData.Variables.Single(v => v.Id == id).Default).Material).ToArray();
			Assert.IsTrue(materials.All(material => material != null));
			CollectionAssert.AllItemsAreUnique(materials);
			return materials;
		}

		private static ResultNodeExecutor BuildGraph(PcgExecGraph graph, PcgComponent host, Type modelType, params PcgSubGraph[] sources)
		{
			var data = host.GraphData;
			data.Nodes.Add(new PlaneSurfaceNode
			{
				NodeId = 1,
				Count = 2,
				PointMode = GeneratePointMode.SurfaceRegular,
				Offset = new Vector3(1f, 2f, 3f),
				Seed = 19,
				Size = 6f
			});
			for (int i = 0; i < sources.Length; i++)
			{
				data.Nodes.Add(new SubGraphNode { NodeId = 2 + i, SubGraph = sources[i] });
			}
			var model = (PcgNode)Activator.CreateInstance(modelType);
			model.NodeId = 5;
			modelType.GetField("SwitchHeight").SetValue(model, SwitchHeight);
			modelType.GetField("CullHeight").SetValue(model, CullHeight);
			data.Nodes.Add(model);
			data.Nodes.Add(new ResultNode { NodeId = 6 });
			data.NextNodeId = 7;

			graph.Host = host;
			graph.Bind(data, host.EnsureGraphId());
			Connect(1, "Results", 5, "Points");
			Connect(2, ModelPort(sources[0]), 5, "Model");
			Connect(3, ModelPort(sources[1]), 5, "Distant");
			Connect(4, ModelPort(sources[2]), 5, "Collision");
			Connect(5, "Results", 6, nameof(ResultNode.Instances));
			return (ResultNodeExecutor)graph.GetExecutor(6);

			void Connect(int source, string output, int target, string input)
			{
				var from = graph.GetOutputPort(graph.GetExecutor(source), output);
				var to = graph.GetInputPort(graph.GetExecutor(target), input);
				Assert.IsTrue(graph.Connect(from, to), $"{source}.{output} -> {target}.{input}");
			}
		}

		private static string ModelPort(PcgSubGraph graph)
		{
			var model = graph.GraphData.Nodes.OfType<SubGraphOutputNode>().Single(output => output.Name == "Model");
			return "o" + model.NodeId;
		}

		private static Mesh[] CheckPlacement(PcgExecGraph graph, MeshInstanceMaker maker, Material[] detailed, Material[] distant)
		{
			Assert.AreEqual(1, maker.Items.Count);
			Assert.AreEqual(2, maker.ObjectsCount);
			Assert.AreEqual(2, maker.Parent.childCount);
			var roots = maker.Items.Single().Objects;
			var parts = new[] { ModelPart(graph, 2), ModelPart(graph, 3), ModelPart(graph, 4) };
			var shared = new Mesh[3];
			for (int i = 0; i < roots.Count; i++)
			{
				var root = roots[i];
				Assert.AreEqual(new Vector3(-2f, 2f, i * 6f), root.transform.localPosition);
				Assert.AreEqual(Vector3.one, root.transform.localScale);
				Assert.AreEqual(2, root.GetComponentsInChildren<MeshRenderer>(true).Length);
				var levels = root.GetComponent<LODGroup>().GetLODs();
				Assert.AreEqual(2, levels.Length);
				Assert.AreEqual(SwitchHeight, levels[0].screenRelativeTransitionHeight, 0.0001f);
				Assert.AreEqual(CullHeight, levels[1].screenRelativeTransitionHeight, 0.0001f);
				var collider = root.GetComponentsInChildren<MeshCollider>(true).Single();
				Assert.AreSame(root, collider.gameObject);

				var meshes = new[]
				{
					CheckRenderer(levels[0], detailed),
					CheckRenderer(levels[1], distant),
					collider.sharedMesh
				};
				CollectionAssert.AllItemsAreUnique(meshes);
				for (int part = 0; part < meshes.Length; part++)
				{
					var mesh = meshes[part];
					Assert.IsTrue(mesh != null);
					if (i == 0)
					{
						shared[part] = mesh;
						CollectionAssert.AreEqual(parts[part].Vertices, mesh.vertices);
						Assert.AreEqual(parts[part].Triangles.Length, mesh.triangles.Length);
					}
					else
					{
						Assert.AreSame(shared[part], mesh);
					}
				}
			}
			return shared;
		}

		private static Mesh CheckRenderer(LOD level, Material[] materials)
		{
			var renderer = level.renderers.Single();
			CollectionAssert.AreEqual(materials, renderer.sharedMaterials);
			var mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
			Assert.AreEqual(materials.Length, mesh.subMeshCount);
			for (int i = 0; i < mesh.subMeshCount; i++)
			{
				Assert.Greater(mesh.GetIndexCount(i), 0u);
			}
			return mesh;
		}

		private static MeshInstanceData ModelPart(PcgExecGraph graph, int id)
		{
			var source = (SubGraphNodeExecutor)graph.GetExecutor(id);
			var port = source.GetOutputPort(ModelPort(source.Data.SubGraph));
			var instances = (IReadOnlyList<InstanceData>)source.GetValue(port);
			return (MeshInstanceData)instances.Single();
		}

		private static void ReleaseOutputs(PcgExecGraph graph)
		{
			foreach (var executor in graph.Executors)
			{
				if (executor is SubGraphNodeExecutor subGraph && subGraph.Inner != null)
				{
					ReleaseOutputs(subGraph.Inner);
				}
				executor.ReleaseOutputs();
			}
		}
	}
}

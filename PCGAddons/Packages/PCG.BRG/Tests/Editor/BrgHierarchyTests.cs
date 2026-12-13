using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using PCG.Exec;
using PCG.GraphModel;
using PCG.Instances;
using PCG.Points;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace PCG.BRG.Tests
{
	public sealed class BrgHierarchyTests
	{
		private PcgExecGraph _graph;
		private GameObjectToBrgNode _node;
		private GameObjectToBrgNodeExecutor _converter;
		private GameObject _tree;
		private LODGroup _group;
		private Mesh _mesh;
		private Material _bark;
		private Material _leaves;
		private MeshRenderer[] _renderers;

		[SetUp]
		public void SetUp()
		{
			var data = new PcgGraphData();
			PcgGraphUpgrade.StampCurrent(data, PcgGraphUpgradeRegistry.Default);
			_graph = new PcgExecGraph();
			_graph.Bind(data, "brg-lod");
			_node = (GameObjectToBrgNode)_graph.AddNode(typeof(GameObjectToBrgNode), Vector2.zero);
			_converter = (GameObjectToBrgNodeExecutor)_graph.GetExecutor(_node);
		}

		[TearDown]
		public void TearDown()
		{
			foreach (var executor in _graph.Executors)
			{
				executor.ReleaseOutputs();
			}
			Object.DestroyImmediate(_tree);
			Object.DestroyImmediate(_mesh);
			Object.DestroyImmediate(_bark);
			Object.DestroyImmediate(_leaves);
		}

		[Test]
		public void FormatOneKeepsSingleMeshAndExistingConnections()
		{
			var source = _graph.GetExecutor(_graph.AddNode(typeof(BrgTestSourceNode), Vector2.zero));
			Assert.IsTrue(_graph.Connect(source.GetOutputPort("Instances"), _converter.GetInputPort("Instances")));
			var registry = PcgGraphUpgradeRegistry.Default;
			var data = _graph.Data;
			var edges = data.Edges.ToArray();
			PcgGraphUpgrade.StampCurrent(data, registry);
			var version = data.LibraryVersions.Single(v => v.Library == "com.elmortem.pcg.brg");
			version.Format = 1;
			_node.Enabled = false;
			_node.CellSize = 0;
			_node.MaxItems = 0;
			var report = PcgGraphUpgrade.Run(data, null, registry, false);
			Assert.IsTrue(report.Changed);
			Assert.IsEmpty(report.Errors);
			Assert.AreEqual(2, version.Format);
			Assert.AreEqual(BrgPrototypeMode.SingleMesh, _node.Prototype);
			Assert.IsFalse(_node.Enabled);
			Assert.AreEqual(64, _node.CellSize);
			Assert.AreEqual(1024, _node.MaxItems);
			CollectionAssert.AreEqual(edges, data.Edges);
			Assert.IsFalse(PcgGraphUpgrade.Run(data, null, registry, false).Changed);
		}

		[UnityTest]
		public IEnumerator ThreeLevelsKeepPartTransformsColorsThresholdsAndShadows()
		{
			CreateTree();
			return UniTask.ToCoroutine(async () =>
			{
				_node.ColorSelector = "tint";
				_node.CellSize = 8;
				_node.MaxItems = 1;
				var source = (BrgTestSourceNodeExecutor)_graph.GetExecutor(_graph.AddNode(typeof(BrgTestSourceNode), Vector2.zero));
				Assert.IsTrue(_graph.Connect(source.GetOutputPort("Instances"), _converter.GetInputPort("Instances")));
				source.Instances.Value = _node.Instances;
				await Compute();
				var batch = (BrgHierarchyData)_converter.Results.Value.Single();
				Assert.AreEqual(6, batch.Parts.Length);
				Assert.AreEqual(8, batch.CellSize);
				Assert.AreEqual(1, batch.MaxItems);
				Assert.AreEqual(_group.localReferencePoint, batch.LodCenter);
				Assert.AreEqual(_group.size, batch.LodSize);
				StringAssert.Contains("Blocks 2", _converter.NodeInfo);
				StringAssert.Contains("Materials 2", _converter.NodeInfo);
				StringAssert.Contains("Triangles (all LODs) 12", _converter.NodeInfo);
				for (int i = 0; i < 6; i++)
				{
					var part = batch.Parts[i];
					Assert.AreEqual(i / 2, part.Lod);
					Assert.AreEqual(i % 2, part.Submesh);
					Assert.AreSame(i % 2 == 0 ? _bark : _leaves, part.Material);
					Assert.AreSame(_mesh, part.Mesh);
					Assert.AreEqual(ShadowCastingMode.TwoSided, part.Shadows);
					Assert.IsFalse(part.ReceiveShadows);
					Assert.AreEqual(3u, part.RenderingLayers);
					var expected = _tree.transform.worldToLocalMatrix * _renderers[i / 2].localToWorldMatrix;
					Assert.Less(Vector3.Distance(expected.MultiplyPoint(Vector3.one), part.LocalMatrix.MultiplyPoint(Vector3.one)), 1e-4f);
				}
				Assert.AreEqual(float.MaxValue, batch.Parts[0].MaxHeight);
				Assert.AreEqual(0.6f, batch.Parts[2].MaxHeight);
				Assert.AreEqual(0.3f, batch.Parts[2].MinHeight);
				Assert.AreEqual(0.05f, batch.Parts[5].MinHeight);
				Assert.AreEqual(new float3(2, 4, 6), batch.Points.GetScale3(1));
				Assert.AreEqual(new float4(1, 0.5f, 0.25f, 1), batch.Points.Attributes.Get<float4>(BrgHierarchyData.ColorColumn, 1));
				int version = _converter.GetVersionSalt();
				_renderers[1].transform.localPosition += Vector3.forward;
				Assert.AreNotEqual(version, _converter.GetVersionSalt());
				version = _converter.GetVersionSalt();
				var levels = _group.GetLODs();
				levels[1].screenRelativeTransitionHeight = 0.4f;
				_group.SetLODs(levels);
				Assert.AreNotEqual(version, _converter.GetVersionSalt());
				var dependencies = new List<Object>();
				_converter.CollectExternalObjects(dependencies);
				CollectionAssert.IsSubsetOf(new Object[] { _leaves, _bark, _mesh, _group, _renderers[1].transform }, dependencies);

				Object.DestroyImmediate(_group);
				var lodRoot = new GameObject("Child LOD");
				lodRoot.transform.SetParent(_tree.transform, false);
				lodRoot.transform.localPosition = Vector3.up * 3;
				lodRoot.transform.localScale = new Vector3(1, 10, 1);
				foreach (var renderer in _renderers)
				{
					renderer.transform.SetParent(lodRoot.transform, false);
				}
				_group = lodRoot.AddComponent<LODGroup>();
				_group.SetLODs(levels);
				_group.localReferencePoint = Vector3.up;
				_group.size = 1;
				foreach (var instance in _node.Instances)
				{
					instance.Point.Scale = 1;
					instance.Scale3 = new float3(10, 1, 1);
				}
				await Compute();
				var host = new GameObject("LOD placement test");
				try
				{
					host.SetActive(false);
					var maker = host.AddComponent<BrgInstanceMaker>();
					maker.Parent = host.transform;
					Assert.IsTrue(await maker.TryAdd("lod-test", "", _converter.Results.Value));
					var blocks = host.GetComponentsInChildren<global::BRG.BrgHierarchyRenderer>(true);
					Assert.AreEqual(2, blocks.Length);
					foreach (var block in blocks)
					{
						var item = block.Items.Single();
						Assert.AreEqual(10f, item.Height, 1e-4f);
						Assert.AreEqual(13f, item.Center.y, 1e-4f);
					}
				}
				finally
				{
					Object.DestroyImmediate(host);
				}
			});
		}

		[UnityTest]
		public IEnumerator NoGroupUsesOneLevelAndWhiteColor()
		{
			CreateTree();
			return UniTask.ToCoroutine(async () =>
			{
				Object.DestroyImmediate(_group);
				_renderers[2].gameObject.SetActive(false);
				_node.ShadowMode = BrgShadowMode.Off;
				await Compute();
				var batch = (BrgHierarchyData)_converter.Results.Value.Single();
				Assert.AreEqual(4, batch.Parts.Length);
				Assert.IsTrue(batch.Parts.All(p => p.Lod == 0 && p.Shadows == ShadowCastingMode.Off && !p.ReceiveShadows));
				Assert.AreEqual(new float4(1), batch.Points.Attributes.Get<float4>(BrgHierarchyData.ColorColumn, 0));
			});
		}

		[UnityTest]
		public IEnumerator MalformedRowsAndPartsIdentifyTheSource()
		{
			CreateTree();
			return UniTask.ToCoroutine(async () =>
			{
				_node.ColorSelector = "tint";
				_node.Instances[1].Attributes.RemoveColumn("tint");
				await Error("row 1");
				_node.ColorSelector = "";
				var second = _renderers[1];
				second.sharedMaterials = new[] { _bark };
				await Error("LOD 1", "submeshes");
				second.sharedMaterials = new[] { _bark, _leaves };
				second.GetComponent<MeshFilter>().sharedMesh = null;
				await Error("LOD 1", "mesh");
				second.GetComponent<MeshFilter>().sharedMesh = _mesh;
				var unsupported = new GameObject("Animated");
				unsupported.transform.SetParent(_tree.transform);
				unsupported.AddComponent<SkinnedMeshRenderer>();
				await Error("Animated", "SkinnedMeshRenderer");
				Object.DestroyImmediate(unsupported);
				_leaves.shader = Shader.Find("Standard");
				await Error("submesh 1", "shader");
			});
		}

		private void CreateTree()
		{
			var pipeline = GraphicsSettings.currentRenderPipeline;
			if (pipeline == null || !SystemInfo.supportsInstancing)
			{
				Assert.Ignore("A scriptable render pipeline and instancing are required.");
			}
			var shader = Shader.Find(pipeline.renderPipelineShaderTag == "HDRenderPipeline" ? "HDRP/Lit" : "Universal Render Pipeline/Lit");
			Assert.IsNotNull(shader);
			_bark = new Material(shader);
			_leaves = new Material(shader);
			_mesh = new Mesh
			{
				vertices = new[] { Vector3.zero, Vector3.up, Vector3.right, Vector3.forward },
				subMeshCount = 2
			};
			_mesh.SetTriangles(new[] { 0, 1, 2 }, 0);
			_mesh.SetTriangles(new[] { 2, 1, 3 }, 1);
			_tree = new GameObject("Tree");
			_tree.transform.position = Vector3.forward * 16;
			_group = _tree.AddComponent<LODGroup>();
			_renderers = new MeshRenderer[3];
			var levels = new LOD[3];
			var heights = new[] { 0.6f, 0.3f, 0.05f };
			for (int i = 0; i < 3; i++)
			{
				var child = new GameObject("Leaves " + i);
				child.transform.SetParent(_tree.transform, false);
				child.transform.SetLocalPositionAndRotation(Vector3.up * (i + 1), Quaternion.Euler(0, 30, 0));
				child.transform.localScale = new Vector3(1, 2, 3);
				child.AddComponent<MeshFilter>().sharedMesh = _mesh;
				var renderer = child.AddComponent<MeshRenderer>();
				renderer.sharedMaterials = new[] { _bark, _leaves };
				renderer.shadowCastingMode = ShadowCastingMode.TwoSided;
				renderer.receiveShadows = false;
				renderer.renderingLayerMask = 3u;
				_renderers[i] = renderer;
				levels[i] = new LOD(heights[i], new Renderer[] { renderer });
			}
			_group.SetLODs(levels);
			_group.localReferencePoint = Vector3.up * 2;
			_group.size = 5;
			_node.Prototype = BrgPrototypeMode.RendererHierarchy;
			for (int i = 0; i < 2; i++)
			{
				var instance = new GameObjectInstanceData
				{
					Prefab = _tree, Scale3 = new float3(1, 2, 3),
					Point = new PointData { Scale = 2, Normal = math.up(), Position = new float3(i, 0, 0) }
				};
				instance.Attributes.Set("tint", 0, new float4(i, 0.5f, 0.25f, 1));
				_node.Instances.Add(instance);
			}
		}

		private async UniTask Error(params string[] details)
		{
			try
			{
				await Compute();
				Assert.Fail("Expected a conversion error.");
			}
			catch (InvalidOperationException error)
			{
				foreach (var detail in details)
				{
					StringAssert.Contains(detail, error.Message);
				}
			}
		}

		private async UniTask Compute()
		{
			_converter.IsComputing = true;
			try
			{
				await _converter.ComputeAsync(CancellationToken.None);
			}
			finally
			{
				_converter.IsComputing = false;
			}
		}
	}
}

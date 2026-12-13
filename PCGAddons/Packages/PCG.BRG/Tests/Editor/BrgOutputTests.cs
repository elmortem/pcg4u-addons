using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using BRG;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using PCG.Builds;
using PCG.Exec;
using PCG.GraphModel;
using PCG.Instances;
using PCG.Points;
using PCG.SubGraphs;
using PCG.Utilities;
using PCG.Values;
using Unity.Mathematics;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace PCG.BRG.Tests
{
	public sealed class BrgOutputTests
	{
		private GameObject _prefab;
		private PcgComponent _host;
		private readonly List<PcgExecGraph> _graphs = new();
		private readonly List<Object> _objects = new();

		[SetUp]
		public void SetUp()
		{
			_prefab = Track(GameObject.CreatePrimitive(PrimitiveType.Cube));
			_host = CreateHost();
		}

		private T Track<T>(T item) where T : Object
		{
			item.hideFlags = HideFlags.HideAndDontSave;
			_objects.Add(item);
			return item;
		}

		private PcgComponent CreateHost()
		{
			return Track(new GameObject("BRG Test")).AddComponent<PcgComponent>();
		}

		[TearDown]
		public void TearDown()
		{
			foreach (var graph in _graphs)
			{
				foreach (var executor in graph.Executors)
				{
					executor.ReleaseOutputs();
				}
			}
			_graphs.Clear();
			foreach (var item in _objects)
			{
				if (item != null)
				{
					Object.DestroyImmediate(item);
				}
			}
			_objects.Clear();
		}

		private static PcgEdge Edge(int source, string output, int target, string input)
		{
			return new PcgEdge { FromNodeId = source, FromPort = output, ToNodeId = target, ToPort = input };
		}

		private PcgExecGraph Bind(PcgComponent host, int resultId)
		{
			var data = host.GraphData;
			data.Nodes.Add(new ResultNode { NodeId = resultId });
			data.NextNodeId = resultId + 1;
			PcgGraphUpgrade.StampCurrent(data, PcgGraphUpgradeRegistry.Default);
			var graph = new PcgExecGraph { Host = host };
			_graphs.Add(graph);
			graph.Bind(data, host.EnsureGraphId(), new PcgNodeAddress(), PcgExecGraphBindOptions.Authoring);
			return graph;
		}

		private void ConnectPoints(PcgGraphData data)
		{
			data.Nodes.Add(new BrgTestSourceNode { NodeId = 1, Count = 1 });
			data.Nodes.Add(new BrgOutputNode { NodeId = 2, Prefab = _prefab, Group = "Plants" });
			data.Edges.Add(Edge(1, "Points", 2, "Points"));
		}

		[UnityTest]
		public IEnumerator PointsSplitOnCapacityAndClearByOwner()
		{
			return UniTask.ToCoroutine(async () =>
			{
				var data = _host.GraphData;
				ConnectPoints(data);
				data.Edges.Add(Edge(2, "Results", 3, "Instances"));
				var graph = Bind(_host, 3);
				var source = (BrgTestSourceNodeExecutor)graph.GetExecutor(1);
				var output = (BrgOutputNodeExecutor)graph.GetExecutor(2);
				var result = (ResultNodeExecutor)graph.GetExecutor(3);
				foreach (var count in new[] { 0, 1, 65000, 65001, 0, 1 })
				{
					source.Data.Count = count;
					source.OnParametersChanged();
					Assert.IsTrue(await result.GenerateAsync());
					Assert.AreEqual(count == 0 ? 0 : 1, output.Results.Value.Count);
					Assert.IsTrue(_host.IsGenerated("2", output.EffectiveVersion));
					var containers = _host.GetComponentsInChildren<BrgContainer>();
					Assert.AreEqual((count + 64999) / 65000, containers.Length);
					for (int i = 0; i < containers.Length; i++)
					{
						var block = containers[i];
						Assert.AreEqual("Plants", block.transform.parent.name);
						Assert.AreEqual(Math.Min(count - 65000 * i, 65000), block.Items.Length);
						Assert.AreEqual(i * 65000, block.Items[0].Position.x);
						Assert.AreEqual(Vector3.one * 2, block.Items[0].Scale);
						Assert.AreEqual(Color.white, block.Items[0].Color);
						Assert.AreSame(BrgOutputNodeExecutor.DefaultMemcpy, block.Memcpy);
					}
				}
				var previous = _host.GetComponentInChildren<BrgContainer>();
				Assert.IsTrue(await result.GenerateAsync());
				Assert.AreSame(previous, _host.GetComponentInChildren<BrgContainer>());
				Assert.AreEqual(1, _host.GetComponents<BrgInstanceMaker>().Length);
				Assert.AreEqual(0, _host.GetComponentsInChildren<MeshRenderer>().Length);
				await result.ClearAsync();
				Assert.AreEqual(0, _host.ObjectsCount);
				Assert.IsTrue(await result.GenerateAsync());
				graph.DisconnectAll(graph.GetOutputPort(output, "Results"));
				Assert.IsTrue(await result.GenerateAsync());
				Assert.AreEqual(0, _host.ObjectsCount);
				Assert.AreEqual(0, _host.GetGeneratedVersion("2"));
			});
		}

		[UnityTest]
		public IEnumerator BatchesMergeConverterAndIndependentSourcesInStableOrder()
		{
			return UniTask.ToCoroutine(async () =>
			{
				var other = Track(GameObject.CreatePrimitive(PrimitiveType.Sphere));
				var data = _host.GraphData;
				data.Nodes.Add(new BrgTestSourceNode { NodeId = 1, Prefab = _prefab, Count = 2, Offset = 10 });
				data.Nodes.Add(new BrgTestSourceNode { NodeId = 2, Prefab = other, Count = 1, Offset = 20 });
				data.Nodes.Add(new BrgTestSourceNode { NodeId = 3, Prefab = _prefab, Count = 1, Offset = 30 });
				data.Nodes.Add(new GameObjectToBrgNode { NodeId = 4 });
				data.Nodes.Add(new BrgOutputNode { NodeId = 5, Mode = BrgOutputMode.Batches });
				data.Edges.Add(Edge(1, "Instances", 4, "Instances"));
				data.Edges.Add(Edge(4, "Results", 5, "Batches"));
				data.Edges.Add(Edge(2, "Batches", 5, "Batches"));
				data.Edges.Add(Edge(3, "Batches", 5, "Batches"));
				data.Edges.Add(Edge(5, "Results", 6, "Instances"));
				var graph = Bind(_host, 6);
				Assert.IsTrue(await ((ResultNodeExecutor)graph.GetExecutor(6)).GenerateAsync());
				var output = (BrgOutputNodeExecutor)graph.GetExecutor(5);
				var batches = output.Results.Value;
				Assert.AreEqual(2, batches.Count);
				Assert.AreSame(_prefab, batches[0].Prefab);
				Assert.AreSame(other, batches[1].Prefab);
				var containers = _host.GetComponentsInChildren<BrgContainer>();
				Assert.AreEqual(2, containers.Length);
				var items = containers[0].Items;
				Assert.AreEqual(3, items.Length);
				Assert.AreEqual(new Vector3(4, 6, 8), items[0].Scale);
				Assert.AreEqual(10, items[0].Position.x);
				Assert.AreEqual(11, items[1].Position.x);
				Assert.AreEqual(30, items[2].Position.x);
				Assert.AreEqual(Vector3.one * 2, items[2].Scale);
			});
		}

		[UnityTest]
		public IEnumerator NestedOutputKeepsSharedSubgraphHostsIndependent()
		{
			return UniTask.ToCoroutine(async () =>
			{
				var sub = Track(ScriptableObject.CreateInstance<PcgSubGraph>());
				sub.GraphData = new PcgGraphData { NextNodeId = 4 };
				ConnectPoints(sub.GraphData);
				sub.GraphData.Nodes.Add(new SubGraphOutputNode { NodeId = 3, Value = new InstanceDatasValue() });
				sub.GraphData.Edges.Add(Edge(2, "Results", 3, SubGraphOutputNode.PortKey));
				PcgGraphUpgrade.StampCurrent(sub.GraphData, PcgGraphUpgradeRegistry.Default);
				var second = CreateHost();
				second.transform.position = new Vector3(14, 23, -8);
				ResultNodeExecutor Root(PcgComponent host)
				{
					host.GraphData.Nodes.Add(new SubGraphNode { NodeId = 1, SubGraph = sub });
					host.GraphData.Edges.Add(Edge(1, "o3", 2, "Instances"));
					return (ResultNodeExecutor)Bind(host, 2).GetExecutor(2);
				}
				var firstResult = Root(_host);
				var secondResult = Root(second);
				var (firstOk, secondOk) = await UniTask.WhenAll(firstResult.GenerateAsync(), secondResult.GenerateAsync());
				Assert.IsTrue(firstOk && secondOk);
				foreach (var host in new[] { _host, second })
				{
					Assert.IsTrue(host.HasOwnedObjects("1/2"));
					Assert.AreEqual(host.transform.position, host.GetComponentInChildren<BrgContainer>().Items[0].Position);
				}
				await firstResult.ClearAsync();
				Assert.AreEqual(0, _host.ObjectsCount);
				Assert.AreEqual(1, second.ObjectsCount);
			});
		}

		private BrgInstanceMaker Maker()
		{
			var maker = _host.gameObject.AddComponent<BrgInstanceMaker>();
			maker.Parent = _host.transform;
			maker.MemcpyShader = BrgOutputNodeExecutor.DefaultMemcpy;
			Assert.IsNotNull(maker.MemcpyShader);
			return maker;
		}

		private BrgInstanceData Batch()
		{
			var batch = new BrgInstanceData { Prefab = _prefab };
			batch.Points.Add(new PointData
			{
				Position = new float3(7, 2, -3),
				Scale = 2.5f,
				Angle = 37,
				Normal = math.normalize(new float3(1, 3, 2))
			});
			batch.Points.Attributes.EnsureColumn<float3>(PcgPointAttributes.Scale3).Values[0] = new float3(2, 3, 4);
			return batch;
		}

		[UnityTest]
		public IEnumerator WorldCornersMatchChildMeshWithDifferentParent()
		{
			return UniTask.ToCoroutine(async () =>
			{
				var maker = Maker();
				_host.transform.SetPositionAndRotation(new Vector3(40, -3, 2), Quaternion.Euler(14, -55, 11));
				_host.transform.localScale = Vector3.one * 1.25f;
				maker.Parent = Track(new GameObject("Separate parent")).transform;
				maker.Parent.SetPositionAndRotation(new Vector3(-3, -7, -23), Quaternion.Euler(-19, 17, 4));
				var root = Track(new GameObject("Child prototype"));
				_prefab.transform.SetParent(root.transform, false);
				_prefab.transform.localPosition = new Vector3(0.7f, -1.1f, 2);
				_prefab.transform.localRotation = Quaternion.Euler(0, 90, 0);
				_prefab.transform.localScale = new Vector3(1, 0.7f, 2);
				var batch = Batch();
				batch.Prefab = root;
				Assert.IsTrue(await maker.TryAdd("1", null, new[] { batch }));
				var block = maker.Parent.GetComponentInChildren<BrgContainer>();
				var item = block.Items[0];
				var trs = Matrix4x4.TRS(item.Position, Quaternion.Euler(item.Rotation), item.Scale);
				var reference = Track(Object.Instantiate(root, _host.transform));
				reference.transform.localPosition = batch.Points[0].Position;
				reference.transform.localRotation = batch.Points[0].Rotation;
				reference.transform.localScale = new Vector3(5, 7.5f, 10);
				var child = reference.transform.GetChild(0);
				var bounds = block.Mesh.bounds;
				for (int i = 0; i < 8; i++)
				{
					var sign = new Vector3((i & 1) == 0 ? 1 : -1, (i & 2) == 0 ? 1 : -1, (i & 4) == 0 ? 1 : -1);
					var corner = bounds.center + Vector3.Scale(sign, bounds.extents);
					Assert.Less(Vector3.Distance(child.TransformPoint(corner), trs.MultiplyPoint3x4(corner)), 0.001f);
				}
			});
		}

		[UnityTest]
		public IEnumerator MissingShaderShearAndCancellationKeepPreviousCommit()
		{
			return UniTask.ToCoroutine(async () =>
			{
				var maker = Maker();
				var batch = Batch();
				Assert.IsTrue(await maker.TryAdd("1", "original", new[] { batch }));
				var previous = _host.GetComponentInChildren<BrgContainer>();
				maker.MemcpyShader = null;
				try
				{
					await maker.TryAdd("1", "new", new[] { batch });
					Assert.Fail("A missing shader must fail.");
				}
				catch (InvalidOperationException ex)
				{
					StringAssert.Contains("Memcpy", ex.Message);
				}

				maker.MemcpyShader = BrgOutputNodeExecutor.DefaultMemcpy;
				_host.transform.localScale = new Vector3(1, 2, 3);
				try
				{
					await maker.TryAdd("1", "new", new[] { batch });
					Assert.Fail("A sheared transform must fail.");
				}
				catch (Exception ex)
				{
					StringAssert.Contains("shear", ex.ToString());
					StringAssert.Contains("row 0", ex.ToString());
				}
				_host.transform.localScale = Vector3.one;
				var run = PcgEditorBridge.RunIndexed;
				using var cancel = new CancellationTokenSource();
				try
				{
					PcgEditorBridge.RunIndexed = (owner, count, action, token) =>
					{
						action(0);
						cancel.Cancel();
						return UniTask.CompletedTask;
					};
					await maker.TryAdd("1", "new", new[] { batch, batch }, cancel.Token);
					Assert.Fail("Cancellation must abort the replacement.");
				}
				catch (OperationCanceledException)
				{
					Assert.IsTrue(cancel.IsCancellationRequested);
				}
				finally
				{
					PcgEditorBridge.RunIndexed = run;
				}
				Assert.AreSame(previous, _host.GetComponentInChildren<BrgContainer>());
				Assert.AreEqual(1, maker.ObjectsCount);
				Assert.AreEqual(1, maker.Groups.Count);
			});
		}

		[UnityTest]
		public IEnumerator BuildStripsAuthoringAndRetainsBakedContainer()
		{
			return UniTask.ToCoroutine(async () =>
			{
				var scene = EditorSceneManager.NewPreviewScene();
				try
				{
					var maker = Maker();
					var root = _host.gameObject;
					SceneManager.MoveGameObjectToScene(root, scene);
					await maker.TryAdd("1", null, new[] { Batch() });
					new PcgBuildPreprocessor().OnProcessScene(scene, null);
					Assert.IsTrue(maker == null);
					Assert.IsTrue(_host == null);
					var block = root.GetComponentInChildren<BrgContainer>();
					Assert.AreEqual(1, block.Items.Length);
					Assert.AreSame(_prefab.GetComponent<MeshFilter>().sharedMesh, block.Mesh);
					Assert.AreSame(_prefab.GetComponent<MeshRenderer>().sharedMaterial, block.Material);
					Assert.AreSame(BrgOutputNodeExecutor.DefaultMemcpy, block.Memcpy);
					Assert.AreEqual("Packages/com.elmortem.brg/Resources/SampleMemcpy.compute", AssetDatabase.GetAssetPath(block.Memcpy));
				}
				finally
				{
					EditorSceneManager.ClosePreviewScene(scene);
				}
			});
		}
	}
}

using System.Collections;
using System.Linq;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using PCG.Exec;
using PCG.GraphModel;
using PCG.Instances;
using PCG.Points;
using UnityEngine;
using UnityEngine.TestTools;

namespace PCG.Geometry.Examples.Tests
{
	public sealed class ScatterGroupsTests
	{
		[UnityTest]
		public IEnumerator GenerationReusesUnchangedGroupsAndReleasesBothLevels()
		{
			return UniTask.ToCoroutine(async () =>
			{
				var root = new GameObject("Batch") { hideFlags = HideFlags.HideAndDontSave };
				root.SetActive(false);
				var maker = root.AddComponent<SharedGroupMaker>();
				maker.Parent = root.transform;
				var host = root.AddComponent<PcgComponent>();
				host.InstanceMakerComponents = new Component[] { maker };
				root.SetActive(true);
				var graph = new PcgExecGraph { Host = host };
				graph.Bind(host.GraphData, host.EnsureGraphId());
				var sink = Add<ResultNode>();
				var batch = Add<ScatterGroupsNode>();
				var result = (ResultNodeExecutor)graph.GetExecutor(sink);
				try
				{
					var first = Model("First");
					var second = Model("Second");
					var output = graph.GetExecutor(batch);
					Assert.IsTrue(graph.Connect(output.GetOutputPort("Results"), result.GetInputPort("Instances")));
					await PcgComputeSystem.ResolveAsync(output);
					Assert.AreEqual(0, host.ObjectsCount);
					Assert.IsTrue(await result.GenerateAsync());
					Assert.AreEqual(2, host.ObjectsCount);
					Assert.AreEqual(4, maker.GeneratedMeshes.Count);
					var item = maker.Items.Single(i => i.GroupName == "First").Objects.Single();
					Assert.AreEqual(2, item.GetComponent<LODGroup>().lodCount);
					var id = item.GetInstanceID();
					Assert.IsTrue(await result.GenerateAsync());
					Assert.AreEqual(4, maker.GeneratedMeshes.Count);
					second.Enabled = false;
					graph.GetExecutor(second).OnParametersChanged();
					Assert.IsTrue(await result.GenerateAsync());
					Assert.AreEqual(1, host.ObjectsCount);
					Assert.AreEqual(id, maker.Items.Single().Objects.Single().GetInstanceID());
					Assert.AreEqual(2, maker.GeneratedMeshes.Count);
					first.Sites.Add(new PointData { Scale = 1 });
					graph.GetExecutor(first).OnParametersChanged();
					Assert.IsTrue(await result.GenerateAsync());
					Assert.AreEqual(2, host.ObjectsCount);
					var pair = maker.Items.Single().Objects;
					Assert.AreSame(pair[0].GetComponent<MeshFilter>().sharedMesh, pair[1].GetComponent<MeshFilter>().sharedMesh);
					Assert.AreSame(pair[1].GetComponent<MeshRenderer>(), pair[1].GetComponent<LODGroup>().GetLODs()[0].renderers.Single());
					Assert.AreSame(pair[1].transform.GetChild(0), pair[1].GetComponent<LODGroup>().GetLODs()[1].renderers.Single().transform);
					await result.ClearAsync();
					Assert.AreEqual(0, host.ObjectsCount);
					Assert.IsEmpty(maker.GeneratedMeshes);
					Assert.IsTrue(await result.GenerateAsync());
					Assert.AreEqual(2, host.ObjectsCount);
				}
				finally
				{
					await result.ClearAsync();
					foreach (var executor in graph.Executors)
					{
						executor.ReleaseOutputs();
					}
					Object.DestroyImmediate(root);
				}

				T Add<T>() where T : PcgNode
				{
					return (T)graph.AddNode(typeof(T), Vector2.zero);
				}

				PlaceGroupNode Model(string name)
				{
					var place = Add<PlaceGroupNode>();
					place.Sites = new PcgPointCloud();
					place.Sites.Add(new PointData { Scale = 1 });
					place.Sites.Attributes.EnsureColumn<int>("model").Values[0] = place.ModelId;
					place.Model = new InstanceData[]
					{
						new MeshInstanceData
						{
							Name = name,
							Vertices = new[] { Vector3.zero, Vector3.right, Vector3.up },
							Uvs = new[] { Vector2.zero, Vector2.right, Vector2.up },
							Triangles = new[] { 0, 1, 2 }
						}
					};
					place.Distance = place.Model;
					Assert.IsTrue(graph.Connect(graph.GetExecutor(place).GetOutputPort("Results"), graph.GetExecutor(batch).GetInputPort("Groups")));
					return place;
				}
			});
		}
	}
}

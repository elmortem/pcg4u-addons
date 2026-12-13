using System.Collections;
using System.Threading;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using PCG.Exec;
using PCG.GraphModel;
using PCG.Points;
using PCG.Terrains;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.TestTools;

namespace PCG.Geometry.Tests
{
	public sealed class CheckSurfaceSeamTests
	{
		private TerrainData _terrain;
		private GameObject _host;
		private CheckSurfaceSeamNode _node;
		private CheckSurfaceSeamNodeExecutor _check;
		private PcgExecGraph _graph;

		[SetUp]
		public void SetUp()
		{
			_host = new GameObject("Seam test");
			_terrain = Tile();
			_terrain.SetHoles(8, 8, new bool[8, 8]);
			var data = new PcgGraphData();
			PcgGraphUpgrade.StampCurrent(data, PcgGraphUpgradeRegistry.Default);
			_graph = new PcgExecGraph();
			_graph.Bind(data, "seam");
			_graph.Host = _host.transform;
			_node = (CheckSurfaceSeamNode)_graph.AddNode(typeof(CheckSurfaceSeamNode), Vector2.zero);
			_check = (CheckSurfaceSeamNodeExecutor)_graph.GetExecutor(_node);
			_node.Terrain = _terrain;
			_node.Surface = new GeometryMesh
			{
				Vertices = new[] { new Vector3(8, 0, 8), new Vector3(16, 0, 8), new Vector3(16, 0, 16), new Vector3(8, 0, 16) },
				Triangles = new[] { 0, 2, 1, 0, 3, 2 }
			};
			_node.Ring = Ring(0, 1, 2, 3);
			_node.Step = 4;
			_node.SearchRadius = 2;
		}

		[TearDown]
		public void TearDown()
		{
			foreach (var executor in _graph.Executors)
			{
				executor.ReleaseOutputs();
			}
			Object.DestroyImmediate(_terrain);
			Object.DestroyImmediate(_host);
		}

		[UnityTest]
		public IEnumerator ClosedSeamUsesHoleGridAndWorldHostPose()
		{
			return UniTask.ToCoroutine(async () =>
			{
				await Check();
				Assert.IsTrue(_check.Valid.Value, _check.NodeInfo);
				Assert.AreEqual(64, _check.Passed.Value.Count);
				Assert.Zero(_check.Failed.Value.Count);
				var arc = _check.Metrics.Value.GetColumn<float>("distance").Values;
				for (int i = 0; i < 64; i++)
				{
					Assert.AreEqual(i / 2f, arc[i]);
				}
				int salt = _check.GetVersionSalt();
				_host.transform.position = Vector3.up * 0.03f;
				Assert.AreNotEqual(salt, _check.GetVersionSalt());
				await Check();
				Assert.IsFalse(_check.Valid.Value);
				Assert.AreEqual(64, _check.Failed.Value.Count);
				Assert.AreEqual("HeightGap", Reasons()[0]);
				Assert.AreEqual(0.03f, _check.Metrics.Value.GetColumn<float>("heightGap").Values[0], 1e-5f);
				Assert.IsTrue(_terrain.IsHole(8, 8));
				Assert.Zero(_terrain.GetHeight(8, 8));
			});
		}

		[UnityTest]
		public IEnumerator OneWiderPixelAndMissingTriangleFail()
		{
			return UniTask.ToCoroutine(async () =>
			{
				_terrain.SetHoles(10, 7, new bool[1, 1]);
				await Check();
				Assert.IsFalse(_check.Valid.Value);
				Assert.AreEqual("LateralGap", Reasons()[5]);
				Assert.AreEqual(1, _check.Metrics.Value.GetColumn<float>("lateralGap").Values[5]);
				_terrain.SetHoles(10, 7, new[,] { { true } });
				_node.Surface.Triangles = new[] { 0, 3, 2 };
				await Check();
				Assert.IsFalse(_check.Valid.Value);
				CollectionAssert.Contains(Reasons(), "MissingPatch");
			});
		}

		[UnityTest]
		public IEnumerator MeshFoldAndInvalidRingFailWithDiagnostics()
		{
			return UniTask.ToCoroutine(async () =>
			{
				var v = _node.Surface.Vertices;
				_node.Source = GeometrySurfaceInput.Mesh;
				_node.Patch = new Mesh
				{
					vertices = new[] { v[0], v[1], v[2], v[3], v[0] + Vector3.up, v[1] + Vector3.up, v[2] + Vector3.up },
					triangles = new[] { 0, 2, 1, 0, 3, 2, 4, 6, 5 }
				};
				try
				{
					await Check();
					Assert.IsFalse(_check.Valid.Value);
					CollectionAssert.Contains(Reasons(), "Ambiguous");
					_node.Ring = Ring(0, 2, 1, 3);
					await Check();
					Assert.IsFalse(_check.Valid.Value);
					Assert.Zero(_check.Metrics.Value.Count);
					StringAssert.Contains("intersect", _check.NodeInfo);
					_node.Step = 0;
					await Check();
					StringAssert.Contains("Step", _check.NodeInfo);
				}
				finally
				{
					Object.DestroyImmediate(_node.Patch);
				}
			});
		}

		[UnityTest]
		public IEnumerator SharedEdgeChecksBothTilesAndReevaluatesHoles()
		{
			return UniTask.ToCoroutine(async () =>
			{
				var neighbor = Tile();
				try
				{
					_host.transform.position = new Vector3(16, 0, 0);
					var first = AddSource();
					await Check();
					Assert.IsFalse(_check.Valid.Value, "Connected empty Tiles cannot use the field.");
					first.Source.Value = new PcgTerrainSource(_terrain, float3.zero);
					var second = AddSource();
					second.Source.Value = new PcgTerrainSource(neighbor, new float3(32, 0, 0));
					await Check();
					Assert.IsTrue(_check.Valid.Value, _check.NodeInfo);
					neighbor.SetHoles(0, 10, new bool[1, 1]);
					await Check();
					Assert.IsFalse(_check.Valid.Value);
					Assert.AreEqual("LateralGap", Reasons()[21]);
					Assert.AreEqual(1, _check.Metrics.Value.GetColumn<int>("tile").Values[21]);
				}
				finally
				{
					Object.DestroyImmediate(neighbor);
				}
			});
		}

		private static TerrainData Tile() => new() { heightmapResolution = 33, size = new Vector3(32, 10, 32) };
		private UniTask Check() => _check.ComputeAsync(CancellationToken.None);
		private System.Collections.Generic.IReadOnlyList<string> Reasons() => _check.Metrics.Value.GetManagedColumn<string>("reason").Values;

		private TerrainSourceNodeExecutor AddSource()
		{
			var source = (TerrainSourceNodeExecutor)_graph.GetExecutor(_graph.AddNode(typeof(TerrainSourceNode), Vector2.zero));
			Assert.IsTrue(_graph.Connect(source.GetOutputPort("Source"), _check.GetInputPort("Tiles")));
			return source;
		}

		private PcgPointCloud Ring(params int[] order)
		{
			var result = new PcgPointCloud();
			foreach (int i in order)
			{
				result.Add(new PointData { Position = _node.Surface.Vertices[i], Scale = 1, Density = 1, Normal = math.up() });
			}
			return result;
		}
	}
}

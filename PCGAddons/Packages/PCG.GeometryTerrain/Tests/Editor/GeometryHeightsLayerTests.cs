using System;
using System.Collections;
using System.Threading;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using PCG.Exec;
using PCG.Geometry;
using PCG.GraphModel;
using PCG.Terrain;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace PCG.GeometryTerrain.Tests
{
	public sealed class GeometryHeightsLayerTests
	{
		private PcgExecGraph _graph;
		private TerrainData _terrain;
		private GameObject _host;
		private GeometryHeightsLayerNode _node;
		private GeometryHeightsLayerNodeExecutor _layer;

		[SetUp]
		public void SetUp()
		{
			_host = new GameObject("Height test");
			_terrain = new TerrainData { heightmapResolution = 33, size = new Vector3(32, 50, 32) };
			var data = new PcgGraphData();
			PcgGraphUpgrade.StampCurrent(data, PcgGraphUpgradeRegistry.Default);
			_graph = new PcgExecGraph();
			_graph.Bind(data, "height-layer");
			_graph.Host = _host.transform;
			_node = (GeometryHeightsLayerNode)_graph.AddNode(typeof(GeometryHeightsLayerNode), Vector2.zero);
			_node.Terrain = _terrain;
			_node.Surface = Plane(64, 2);
			_layer = (GeometryHeightsLayerNodeExecutor)_graph.GetExecutor(_node);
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
		public IEnumerator FourGridsShareExactHeightSamplesAndEncodedEdges()
		{
			return UniTask.ToCoroutine(async () =>
			{
				var stack = (TerrainStackSourceNode)_graph.AddNode(typeof(TerrainStackSourceNode), Vector2.zero);
				stack.Terrain = _terrain;
				var reader = (TerrainStackSourceNodeExecutor)_graph.GetExecutor(stack);
				Assert.IsTrue(_graph.Connect(_layer.GetOutputPort("Layer"), reader.GetInputPort("Layers")));
				var values = new float[4][,];
				for (int i = 0; i < 4; i++)
				{
					_node.Sampling = i % 2 == 0 ? HeightSampling.RegularBilinear : HeightSampling.Triangle;
					stack.TerrainOffset = _node.Offset = new Vector3(i % 2 * 32, -5, i / 2 * 32);
					await _layer.ComputeAsync(CancellationToken.None);
					var samples = Samples();
					Assert.Zero(_layer.PointsCount);
					for (int z = 0; z <= 32; z++)
					{
						for (int x = 0; x <= 32; x++)
						{
							float expected = 2 + (x + _node.Offset.x) / 8 + (z + _node.Offset.z) / 4;
							Assert.AreEqual(expected, samples[z * 33 + x]);
						}
					}
					await reader.ComputeAsync(CancellationToken.None);
					Assert.AreNotSame(_terrain, reader.Surface.Value);
					values[i] = reader.Surface.Value.GetHeights(0, 0, 33, 33);
					Assert.AreEqual((samples[0] + 5) / 50, values[i][0, 0], 1e-4f);
				}
				for (int i = 0; i <= 32; i++)
				{
					Assert.AreEqual(values[0][i, 32], values[1][i, 0]);
					Assert.AreEqual(values[2][i, 32], values[3][i, 0]);
					Assert.AreEqual(values[0][32, i], values[2][0, i]);
					Assert.AreEqual(values[1][32, i], values[3][0, i]);
				}
				Assert.Zero(_terrain.GetHeights(16, 16, 1, 1)[0, 0]);
			});
		}

		[UnityTest]
		public IEnumerator RejectsOverhangAndMarksOnlyInvalidSamples()
		{
			return UniTask.ToCoroutine(async () =>
			{
				_node.Sampling = HeightSampling.Triangle;
				var upper = Plane(4, 5);
				var lower = Plane(4, 1);
				var vertices = new Vector3[8];
				upper.Vertices.CopyTo(vertices, 0);
				lower.Vertices.CopyTo(vertices, 4);
				_node.Surface = new GeometryMesh { Vertices = vertices, Triangles = new[] { 0, 2, 1, 3, 1, 2, 4, 6, 5 } };
				await _layer.ComputeAsync(CancellationToken.None);
				Assert.AreEqual(15, _layer.PointsCount);
				Assert.Zero(Samples()[0]);
				Assert.AreEqual(6.5f, Samples()[4 * 33 + 4]);
				_node.Overlap = HeightOverlap.Highest;
				await _layer.ComputeAsync(CancellationToken.None);
				Assert.AreEqual(5, Samples()[0]);
				_node.Overlap = HeightOverlap.Lowest;
				await _layer.ComputeAsync(CancellationToken.None);
				Assert.AreEqual(1, Samples()[0]);
				Assert.Zero(_layer.PointsCount);
				_node.Offset = new Vector3(100, 0, 100);
				await _layer.ComputeAsync(CancellationToken.None);
				Assert.Zero(_layer.Layer.Value.Payload.Bounds.width);
			});
		}

		[UnityTest]
		public IEnumerator MeshHostPoseOpacityAndClampUseWorldMetres()
		{
			return UniTask.ToCoroutine(async () =>
			{
				var plane = Plane(4, 2);
				_node.Source = GeometrySurfaceInput.Mesh;
				_node.Mesh = new Mesh { vertices = plane.Vertices, triangles = plane.Triangles };
				try
				{
					_host.transform.SetPositionAndRotation(new Vector3(3, 1, 8), Quaternion.Euler(0, 90, 0));
					_host.transform.localScale = new Vector3(2, 2, 1);
					_node.Opacity = 0.5f;
					await _layer.ComputeAsync(CancellationToken.None);
					Assert.Zero(Samples()[0]);
					Assert.AreEqual(3.25f, Samples()[4 * 33 + 5], 1e-5f);
					_host.transform.position += Vector3.up * 50;
					_node.OutOfRange = HeightOutOfRange.Clamp;
					await _layer.ComputeAsync(CancellationToken.None);
					Assert.AreEqual(45, _layer.PointsCount);
					Assert.AreEqual(25f, Samples()[4 * 33 + 5]);
				}
				finally
				{
					Object.DestroyImmediate(_node.Mesh);
				}
			});
		}

		[UnityTest]
		public IEnumerator InvalidGridAndCancellationPreserveTerrain()
		{
			return UniTask.ToCoroutine(async () =>
			{
				_node.Surface.Vertices[3].x -= 1;
				try
				{
					await _layer.ComputeAsync(CancellationToken.None);
					Assert.Fail("An irregular grid must fail.");
				}
				catch (ArgumentException e)
				{
					StringAssert.Contains("rectangular", e.Message);
				}
				_node.Surface = Plane(32, 1);
				try
				{
					await _layer.ComputeAsync(new CancellationToken(true));
					Assert.Fail("A cancelled job must not publish a layer.");
				}
				catch (OperationCanceledException)
				{
					Assert.IsNull(_layer.Layer.Value);
					Assert.Zero(_terrain.GetHeights(0, 0, 1, 1)[0, 0]);
				}
			});
		}

		private float[] Samples()
		{
			var layer = _layer.Layer.Value.Payload;
			return PcgTerrainComposition.Empty.WriteLayer(layer).ReadComposite(new RectInt(0, 0, 33, 33), new float[33 * 33]);
		}

		private static GeometryMesh Plane(float size, float y)
		{
			return new GeometryMesh
			{
				Vertices = new[]
				{
					new Vector3(0, y, 0), new Vector3(size, y + size / 8, 0),
					new Vector3(0, y + size / 4, size), new Vector3(size, y + size * 3 / 8, size)
				},
				Triangles = new[] { 0, 2, 1, 3, 1, 2 }
			};
		}
	}
}

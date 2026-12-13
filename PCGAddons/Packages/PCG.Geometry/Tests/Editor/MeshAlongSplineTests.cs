using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using PCG.Exec;
using PCG.GraphModel;
using PCG.Splines;
using PCG.Utilities;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Splines;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace PCG.Geometry.Tests
{
	public sealed class MeshAlongSplineTests
	{
		private Mesh _mesh;

		[SetUp]
		public void CreateSegment()
		{
			_mesh = new Mesh
			{
				vertices = new Vector3[]
				{
					new(-1, 0, 0), new(1, 0, 0), new(-1, 0, 2), new(1, 0, 2),
					new(-1, -.2f, 0), new(1, -.2f, 0), new(-1, -.2f, 2), new(1, -.2f, 2)
				},
				uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one, Vector2.zero, Vector2.right, Vector2.up, Vector2.one },
				subMeshCount = 2
			};
			_mesh.SetTriangles(new[] { 0, 2, 1, 2, 3, 1 }, 0);
			_mesh.SetTriangles(new[] { 0, 1, 4, 1, 5, 4, 2, 6, 3, 3, 6, 7 }, 1);
		}

		[TearDown]
		public void DestroySegment()
		{
			Object.DestroyImmediate(_mesh);
		}

		private static Spline Line(float length)
		{
			return new Spline(new[] { new BezierKnot(float3.zero), new BezierKnot(new float3(0, 0, length)) });
		}

		private GeometryMesh Deform(SegmentSettings settings, params Spline[] paths)
		{
			return SegmentDeformation.Build(SegmentSource.Capture(_mesh),
				paths.Select(SplineSnapshot.Capture).ToArray(), settings, new GeometryWork());
		}

		[TestCase(MeshTiling.Fit, 3, 5, 4)]
		[TestCase(MeshTiling.Whole, 2, 4, 4)]
		[TestCase(MeshTiling.Trim, 3, 5, 2)]
		[TestCase(MeshTiling.Stretch, 1, 5, 4)]
		public void TileCountExtentAndSubmeshes(MeshTiling tiling, int tiles, float length, int caps)
		{
			var result = Deform(new SegmentSettings { Tiling = tiling, MaxStep = 8 }, Line(5));
			Assert.AreEqual(tiles, result.Attributes.GetColumn<int>("tile").Values.Distinct().Count());
			Assert.AreEqual(length, result.Vertices.Max(v => v.z), 1e-5);
			Assert.AreEqual(caps, result.Attributes.GetColumn<int>(GeometryMesh.Surface).Values.Count(i => i == 1));
			Assert.AreEqual(result.Vertices.Length, result.Uvs.Length);
		}

		[TestCase(MeshSeams.Keep, 8)]
		[TestCase(MeshSeams.RemoveInternal, 4)]
		[TestCase(MeshSeams.RemoveAll, 0)]
		public void SeamsHandleOnlyEndPlanes(MeshSeams seams, int count)
		{
			var mesh = Deform(new SegmentSettings { Seams = seams, MaxStep = .5f }, Line(4));
			Assert.AreEqual(count, mesh.Attributes.GetColumn<int>(GeometryMesh.Surface).Values.Count(i => i == 1));
			CheckTriangles(mesh);
		}

		[Test]
		public void EmptySourceGivesEmptyGeometry()
		{
			_mesh.Clear(false);
			Assert.AreEqual(0, Deform(new SegmentSettings(), Line(6)).Count);
		}

		[TestCase(MeshUvMode.Source, 1)]
		[TestCase(MeshUvMode.TileU, 3)]
		[TestCase(MeshUvMode.TileV, 3)]
		[TestCase(MeshUvMode.DistanceU, 6)]
		[TestCase(MeshUvMode.DistanceV, 6)]
		public void MissingUvsGetAPlanarMapping(MeshUvMode mode, float end)
		{
			_mesh.uv = null;
			var mesh = Deform(new SegmentSettings { UvMode = mode, Seams = MeshSeams.RemoveAll }, Line(6));
			bool useU = mode is MeshUvMode.TileU or MeshUvMode.DistanceU;
			Assert.AreEqual(end, mesh.Uvs.Max(uv => useU ? uv.x : uv.y), 1e-5f);
			for (int i = 0; i < mesh.Triangles.Length; i += 3)
			{
				var a = mesh.Uvs[mesh.Triangles[i]];
				var b = mesh.Uvs[mesh.Triangles[i + 1]];
				var c = mesh.Uvs[mesh.Triangles[i + 2]];
				Assert.Greater(Vector3.Cross(b - a, c - a).sqrMagnitude, 1e-14f);
			}
		}

		[Test]
		public void ClipsAndInterpolatesUvOnPartialFinalSegment()
		{
			var mesh = Deform(new SegmentSettings { Tiling = MeshTiling.Trim, UvScale = new Vector2(1, 2) }, Line(3.5f));
			var cut = mesh.Uvs.Where((v, i) => Mathf.Abs(mesh.Vertices[i].z - 3.5f) < 1e-5f).ToArray();
			Assert.IsNotEmpty(cut);
			Assert.IsTrue(cut.All(v => Mathf.Abs(v.y - 1.5f) < 1e-5f));
			CheckTriangles(mesh);
		}

		[Test]
		public void DistancePreservesInputAndTrimsEachSplineSeparately()
		{
			var settings = new SegmentSettings
			{
				StartTrim = 1, EndTrim = .5f, Offset = Vector2.up,
				Scale = new Vector3(2, 3, .5f), UvMode = MeshUvMode.DistanceV
			};
			var a = Deform(settings, Line(4), Line(7));
			Assert.IsTrue(a.Vertices.All(v => Mathf.Abs(v.x) <= 2.001f));
			Assert.AreEqual(.4f, a.Vertices.Min(v => v.y), 1e-5);
			Assert.AreEqual(1, a.Vertices.Min(v => v.z), 1e-5);
			Assert.AreEqual(6.5f, a.Vertices.Max(v => v.z), 1e-5);
			Assert.IsTrue(a.Uvs.Select((p, i) => Mathf.Abs(p.y + 1 - a.Vertices[i].z)).All(e => e < 1e-5f));
			Assert.AreEqual(2, a.Attributes.GetColumn<int>("spline").Values.Distinct().Count());
			Assert.AreEqual(a.GetContentHash(), Deform(settings, Line(4), Line(7)).GetContentHash());
			Assert.AreEqual(-1, _mesh.vertices[0].x);
		}

		[Test]
		public void LongTriangleFollowsCurveWithFlatHandlesAndBank()
		{
			var spline = new Spline(new[]
			{
				new BezierKnot(float3.zero, float3.zero, new float3(0, 0, 8), quaternion.identity),
				new BezierKnot(new float3(10, 1, 10), new float3(-8, 0, 0), float3.zero, quaternion.identity)
			});
			var settings = new SegmentSettings { Tiling = MeshTiling.Stretch, MaxStep = .63f };
			settings.Sample(AnimationCurve.Linear(0, 1, 1, 2), AnimationCurve.Linear(0, 1, 1, 1), AnimationCurve.Linear(0, 0, 1, 24));
			var mesh = Deform(settings, spline);
			Assert.Greater(mesh.Count, 40);
			Assert.IsTrue(mesh.Vertices.Any(v => v.z > 6 && v.x < 3));
			Assert.Greater(mesh.Vertices.Max(v => v.y), 1.5f);
			CheckTriangles(mesh);
		}

		[Test]
		public void ClosedLoopSharesPositionsWithoutInternalCaps()
		{
			var path = new Spline(new[]
			{
				new BezierKnot(float3.zero), new BezierKnot(new float3(0, 0, 8)),
				new BezierKnot(new float3(8, 0, 8)), new BezierKnot(new float3(8, 0, 0))
			}, true);
			var settings = new SegmentSettings { UvMode = MeshUvMode.DistanceV };
			var mesh = Deform(settings, path);
			Assert.IsTrue(mesh.Attributes.GetColumn<int>(GeometryMesh.Surface).Values.All(tag => tag == 0));
			CollectionAssert.AreEquivalent(mesh.Vertices.Where((p, i) => mesh.Uvs[i].y == 0),
				mesh.Vertices.Where((p, i) => mesh.Uvs[i].y == 32));
			CheckTriangles(mesh);
			settings.Sample(AnimationCurve.Linear(0, 1, 1, 3), AnimationCurve.Linear(0, 1, 1, 1), AnimationCurve.Linear(0, 0, 1, 0));
			Assert.Throws<ArgumentException>(() => Deform(settings, path));
		}

		[Test]
		public void DuplicateKnotsVerticalTangentAndNegativeSourceAxis()
		{
			var path = new Spline(new[]
			{
				new BezierKnot(float3.zero), new BezierKnot(float3.zero), new BezierKnot(new float3(0, 5, 0))
			});
			var mesh = Deform(new SegmentSettings { Forward = MeshAxis.NegativeX }, path);
			Assert.AreEqual(5, mesh.Vertices.Max(v => v.y), 1e-5);
			CheckTriangles(mesh);
		}

		[Test]
		public void ValidatesBudgetLengthAndCancellation()
		{
			Assert.AreEqual(0, Deform(new SegmentSettings { EndTrim = 6 }, Line(5)).Count);
			Assert.AreEqual(0, Deform(new SegmentSettings(), Line(0)).Count);
			Assert.Throws<ArgumentException>(() => Deform(new SegmentSettings { MaxStep = .000001f }, Line(5)));
			Assert.Throws<ArgumentException>(() => Deform(new SegmentSettings { Scale = Vector3.zero }, Line(5)));
			Assert.Throws<OperationCanceledException>(() => SegmentDeformation.Build(SegmentSource.Capture(_mesh),
				new[] { SplineSnapshot.Capture(Line(14)) }, new SegmentSettings(), new GeometryWork(new CancellationToken(true))));
		}

		[UnityTest]
		public IEnumerator RealPortsInvalidateMeshAndReadNonReadableSource()
		{
			return UniTask.ToCoroutine(async () =>
			{
				var graph = new PcgExecGraph();
				graph.Bind(new PcgGraphData(), "mesh-along-spline-test");
				var spline = (SplineNode)graph.AddNode(typeof(SplineNode), Vector2.zero);
				spline.Splines.Add(Line(12));
				var bend = (MeshAlongSplineNode)graph.AddNode(typeof(MeshAlongSplineNode), Vector2.right);
				var output = (GeometryOutputNode)graph.AddNode(typeof(GeometryOutputNode), Vector2.up);
				output.DataOnly = true;
				bend.Source = _mesh;
				var exec = (MeshAlongSplineNodeExecutor)graph.GetExecutor(bend);
				var emit = (GeometryOutputNodeExecutor)graph.GetExecutor(output);
				Assert.IsTrue(graph.Connect(graph.GetExecutor(spline).GetOutputPort("Results"), exec.GetInputPort("Splines")));
				Assert.IsTrue(graph.Connect(exec.GetOutputPort("Geometry"), emit.GetInputPort("Geometry")));
				_mesh.UploadMeshData(true);
				try
				{
					await graph.GetExecutor(spline).ComputeAsync(CancellationToken.None);
					await exec.ComputeAsync(CancellationToken.None);
					await emit.ComputeAsync(CancellationToken.None);
					Assert.IsFalse(exec.IsEmpty);
					Assert.AreEqual(1, emit.Results.Value.Count);
					var items = new List<Object>();
					exec.CollectExternalObjects(items);
					CollectionAssert.Contains(items, _mesh);
					int salt = exec.GetVersionSalt();
					var previous = PcgContentVersion.Provider;
					try
					{
						PcgContentVersion.Provider = obj => obj == _mesh ? 101 : previous(obj);
						int first = exec.GetVersionSalt();
						PcgContentVersion.Provider = obj => obj == _mesh ? 102 : previous(obj);
						Assert.AreNotEqual(first, exec.GetVersionSalt());
					}
					finally
					{
						PcgContentVersion.Provider = previous;
					}
					Assert.AreEqual(salt, exec.GetVersionSalt());
				}
				finally
				{
					foreach (var executor in graph.Executors)
					{
						executor.ReleaseOutputs();
					}
				}
			});
		}

		private static void CheckTriangles(GeometryMesh mesh)
		{
			Assert.Greater(mesh.Count, 0);
			for (int i = 0; i < mesh.Triangles.Length; i += 3)
			{
				var a = mesh.Vertices[mesh.Triangles[i]];
				var b = mesh.Vertices[mesh.Triangles[i + 1]];
				var c = mesh.Vertices[mesh.Triangles[i + 2]];
				Assert.Greater(Vector3.Cross(b - a, c - a).sqrMagnitude, 1e-20f);
			}
		}
	}
}

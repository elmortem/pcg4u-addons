using System;
using System.Collections;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using PCG.Exec;
using PCG.GraphModel;
using PCG.Sweep;
using UnityEngine;
using UnityEngine.TestTools;

namespace PCG.Geometry.Tests
{
	public sealed class SetGeometrySurfaceTests
	{
		private static GeometryMesh Source()
		{
			var profile = SweepProfileBuilder.Build(ProfileShape.Rectangle, 2f, 2f, 4, null, true, null);
			var mesh = ProfileSolids.Extrude(profile, 1f, 0, 0, 1, true, new GeometryWork());
			for (int i = 0; i < mesh.Count; i++)
			{
				mesh.Attributes.Set("panelId", i, i + 7);
				mesh.Attributes.Set("weight", i, i * 0.25f);
			}
			return mesh;
		}

		[Test]
		public void AssignmentCopiesAllChannelsAndChangesOnlySurface()
		{
			var source = Source();
			int hash = source.GetContentHash();
			foreach (GeometrySurface surface in Enum.GetValues(typeof(GeometrySurface)))
			{
				var mesh = GeometryOperations.SetSurface(source, surface, new GeometryWork());
				Assert.AreNotSame(source.Vertices, mesh.Vertices);
				Assert.AreNotSame(source.Triangles, mesh.Triangles);
				Assert.AreNotSame(source.Uvs, mesh.Uvs);
				CollectionAssert.AreEqual(source.Vertices, mesh.Vertices);
				CollectionAssert.AreEqual(source.Triangles, mesh.Triangles);
				CollectionAssert.AreEqual(source.Uvs, mesh.Uvs);
				Assert.AreEqual(source.Count, mesh.Attributes.Count);
				Assert.IsTrue(mesh.Attributes.GetColumn<int>(GeometryMesh.Surface).Values.All(v => v == (int)surface));
				CollectionAssert.AreEqual(source.Attributes.GetColumn<int>("panelId").Values,
					mesh.Attributes.GetColumn<int>("panelId").Values);
				CollectionAssert.AreEqual(source.Attributes.GetColumn<float>("weight").Values,
					mesh.Attributes.GetColumn<float>("weight").Values);
				mesh.Attributes.Set("panelId", 0, 99);
				Assert.AreEqual(hash, source.GetContentHash());
			}
		}

		[Test]
		public void MissingSurfaceAndEmptyMeshesAreSupported()
		{
			var work = new GeometryWork();
			var mesh = new GeometryMesh
			{
				Vertices = new[] { Vector3.zero, Vector3.right, Vector3.up },
				Uvs = new[] { Vector2.zero, Vector2.right, Vector2.up },
				Triangles = new[] { 0, 1, 2 }
			};
			var assigned = GeometryOperations.SetSurface(mesh, GeometrySurface.Interior, work);
			Assert.AreEqual(1, assigned.Attributes.Count);
			Assert.AreEqual((int)GeometrySurface.Interior, assigned.Attributes.GetColumn<int>(GeometryMesh.Surface).Values[0]);
			Assert.IsFalse(mesh.Attributes.HasColumn(GeometryMesh.Surface));
			Assert.AreEqual(0, GeometryOperations.SetSurface(null, GeometrySurface.Side, work).Count);
			Assert.AreEqual(0, GeometryOperations.SetSurface(new GeometryMesh(), GeometrySurface.Side, work).Count);
			Assert.Throws<ArgumentException>(() => GeometryOperations.SetSurface(mesh, (GeometrySurface)99, work));
		}

		[Test]
		public void CancellationLeavesSourceUnchanged()
		{
			var mesh = FaceOperations.Subdivide(Source(), 4, new GeometryWork());
			int hash = mesh.GetContentHash();
			using var cancel = new CancellationTokenSource();
			var work = new GeometryWork(cancel.Token, cancel.Cancel);
			Assert.Throws<OperationCanceledException>(() => GeometryOperations.SetSurface(mesh, GeometrySurface.Cap, work));
			Assert.AreEqual(hash, mesh.GetContentHash());
			Assert.Throws<OperationCanceledException>(() => GeometryOperations.SetSurface(mesh, GeometrySurface.Cap,
				new GeometryWork(cancel.Token)));
		}

		[UnityTest]
		public IEnumerator AssignedBranchKeepsItsOwnMaterialSlotAfterMerge()
		{
			return UniTask.ToCoroutine(async () =>
			{
				var graph = new PcgExecGraph();
				graph.Bind(new PcgGraphData(), "geometry-surface");
				try
				{
					var input = (MergeGeometryNodeExecutor)graph.GetExecutor(graph.AddNode(typeof(MergeGeometryNode), Vector2.zero));
					var set = (SetGeometrySurfaceNodeExecutor)graph.GetExecutor(graph.AddNode(typeof(SetGeometrySurfaceNode), Vector2.zero));
					var merge = (MergeGeometryNodeExecutor)graph.GetExecutor(graph.AddNode(typeof(MergeGeometryNode), Vector2.zero));
					Assert.IsTrue(graph.Connect(input.GetOutputPort("Geometry"), set.GetInputPort("Source")));
					Assert.IsTrue(graph.Connect(input.GetOutputPort("Geometry"), merge.GetInputPort("Sources")));
					Assert.IsTrue(graph.Connect(set.GetOutputPort("Geometry"), merge.GetInputPort("Sources")));
					var mesh = Source();
					input.Geometry.Value = mesh;
					int original = mesh.GetContentHash();
					set.Data.Surface = GeometrySurface.Bevel;
					await set.ComputeAsync(CancellationToken.None);
					await merge.ComputeAsync(CancellationToken.None);
					var combined = merge.Geometry.Value;
					var groups = GeometryMaterials.Group(combined, new[] { 0, 0, 0, 3, 0, 0 }, new GeometryWork());
					CollectionAssert.AreEqual(mesh.Triangles, groups[0]);
					CollectionAssert.AreEqual(mesh.Triangles.Select(i => i + mesh.Vertices.Length), groups[3]);
					Assert.AreEqual(original, mesh.GetContentHash());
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
	}
}

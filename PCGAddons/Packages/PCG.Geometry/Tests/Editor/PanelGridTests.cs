using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using NUnit.Framework;
using PCG.Points;
using PCG.Sweep;
using Unity.Mathematics;
using UnityEngine;

namespace PCG.Geometry.Tests
{
	public sealed class PanelGridTests
	{
		private static SweepProfile Profile(float w, float h)
		{
			var points = new Vector2[] { new(-0.5f, -0.5f), new(0.5f, -0.5f), new(0.5f, 0.5f), new(-0.5f, 0.5f) };
			return SectionMath.Profile(SectionMath.Build(null, points, true, new Vector2(w, h), 0, Vector2.zero, 0, 0, 1,
				new GeometryWork()));
		}

		private static GeometryMesh Sheet(float w, float h, params SweepProfile[] openings)
		{
			return ProfileCut.Apply(Profile(w, h), openings, 0, new GeometryWork()).Kept;
		}

		[Test]
		public void APanelAroundAnOpeningHasAHoleAndAnAnchorOnMaterial()
		{
			var sheet = Sheet(4, 4, Profile(2, 2));
			var centers = new PcgPointCloud();
			var result = PanelGrid.Build(sheet, Vector3.right, new Vector2(4, 4), new Vector2(-2, -2),
				0, 0, 0.1f, centers, new GeometryWork());
			Assert.AreEqual(1, centers.Count);
			Assert.AreEqual(12, centers.Attributes.GetColumn<float>("panelArea").Values[0], 1e-5);
			var anchor = centers[0].Position;
			Assert.IsTrue(Math.Abs(anchor.x) > 1 || Math.Abs(anchor.y) > 1);
			Assert.AreEqual(0.1f, anchor.z, 1e-6);
			var roles = result.Attributes.GetColumn<int>(GeometryMesh.Surface).Values;
			Assert.AreEqual(8, roles.Count(role => role == (int)GeometrySurface.PanelTop));
			Assert.AreEqual(16, roles.Count(role => role == (int)GeometrySurface.PanelEdge));
			Assert.AreEqual(12, TopArea(result), 1e-5);
		}

		[Test]
		public void StaggeredRowsCrossTriangleBoundariesAndUseStableCellCoordinates()
		{
			var work = new GeometryWork();
			var source = Sheet(4, 2);
			var origin = new Vector2(-2, -1);
			var centers = new PcgPointCloud();
			var mesh = PanelGrid.Build(source, Vector3.right, Vector2.one, origin, 0.5f, 0, 0.1f, centers, work);
			Assert.AreEqual(9, centers.Count);
			var rows = centers.Attributes.GetColumn<int>("panelRow").Values;
			var cols = centers.Attributes.GetColumn<int>("panelColumn").Values;
			Assert.AreEqual(4, rows.Count(i => i == 0));
			Assert.AreEqual(5, rows.Count(i => i == 1));
			CollectionAssert.AreEquivalent(new[] { -1, 0, 1, 2, 3 }, cols.Where((c, i) => rows[i] == 1));
			Assert.AreEqual(8, TopArea(mesh), 1e-5);
			var denseCenters = new PcgPointCloud();
			var dense = PanelGrid.Build(FaceOperations.Subdivide(source, 2, work), Vector3.right, Vector2.one, origin,
				0.5f, 0, 0.1f, denseCenters, work);
			Assert.AreEqual(centers.GetContentHash(), denseCenters.GetContentHash());
			Assert.AreEqual(mesh.GetContentHash(), dense.GetContentHash());
		}

		[Test]
		public void FragmentsInOneCellGetSeparateAnchorsAndRetainTheirSharedRowAndColumn()
		{
			var work = new GeometryWork();
			var source = Sheet(4, 4, Profile(2, 6));
			var centers = new PcgPointCloud();
			var mesh = PanelGrid.Build(source, Vector3.right, new Vector2(4, 4), new Vector2(-2, -2), 0, 0, 0.2f, centers, work);
			Assert.AreEqual(2, centers.Count);
			CollectionAssert.AreEquivalent(new[] { 0, 1 }, mesh.Attributes.GetColumn<int>("panelId").Values.Distinct());
			Assert.IsTrue(mesh.Attributes.GetColumn<int>("panelRow").Values.All(v => v == 0));
			Assert.IsTrue(mesh.Attributes.GetColumn<int>("panelColumn").Values.All(v => v == 0));
			Assert.AreEqual(8, TopArea(mesh), 1e-5);
		}

		[Test]
		public void RotatedPlaneAndGapPreserveNormalAndPanelArea()
		{
			var work = new GeometryWork();
			var rotated = GeometryOperations.Transform(Sheet(2, 2), Vector3.up * 3, Quaternion.Euler(-90, 0, 0),
				Vector3.one, Vector3.zero, work);
			var centers = new PcgPointCloud();
			var panels = PanelGrid.Build(rotated, Vector3.forward, Vector2.one, Vector2.zero, 0, 0.1f, 0.2f, centers, work);
			Assert.AreEqual(4, centers.Count);
			foreach (var center in centers.Points)
			{
				Assert.AreEqual(1, center.Normal.y, 1e-5);
				Assert.AreEqual(1, math.mul(center.Rotation, new float3(1, 0, 0)).z, 1e-5);
				Assert.AreEqual(3.2f, center.Position.y, 1e-5);
			}
			Assert.AreEqual(4 * 0.9 * 0.9, TopArea(panels), 1e-5);
		}

		[Test]
		public void OffsetCutoutAndStaggeredCellsPreserveAreaAndExcludeTheOpening()
		{
			var work = new GeometryWork();
			var source = Sheet(6, 4, Profile(2.5f, 1.5f));
			var centers = new PcgPointCloud();
			var result = PanelGrid.Build(source, Vector3.right, Vector2.one, new Vector2(0.25f, 0.05f),
				0.5f, 0, 0.1f, centers, work);
			Assert.AreEqual(24 - 2.5 * 1.5, TopArea(result), 1e-4);
			foreach (var point in centers.Points)
			{
				Assert.IsTrue(Math.Abs(point.Position.x) > 1.25 || Math.Abs(point.Position.y) > 0.75);
			}
		}

		[TestCase(false, 1280)]
		[TestCase(true, 1264)]
		public void LargeSurfaceProducesExpectedPanelCountAndReportsCpuTime(bool hole, int expected)
		{
			var surface = hole ? Sheet(40, 32, Profile(4, 4)) : Sheet(40, 32);
			var timings = new double[5];
			int digest = 0;
			for (int run = -1; run < timings.Length; run++)
			{
				var centers = new PcgPointCloud();
				var work = new GeometryWork();
				long start = Stopwatch.GetTimestamp();
				var mesh = PanelGrid.Build(surface, Vector3.right, Vector2.one, Vector2.zero, 0, 0.02f, 0.03f, centers, work);
				long elapsed = Stopwatch.GetTimestamp() - start;
				if (run >= 0)
				{
					timings[run] = elapsed * 1000.0 / Stopwatch.Frequency;
					Assert.AreEqual(digest, mesh.GetContentHash());
				}
				else
				{
					digest = mesh.GetContentHash();
				}
				Assert.AreEqual(expected, centers.Count);
				Assert.AreEqual(expected * 10, mesh.Count);
				Assert.AreEqual(expected * 20, mesh.Vertices.Length);
				Assert.AreEqual(expected * 0.98 * 0.98, TopArea(mesh), 0.01);
			}
			Array.Sort(timings);
			UnityEngine.Debug.Log($"PCG.Geometry Panel Grid CPU  panels={expected} hole={hole} medianMs={timings[2]:F3} maxMs={timings[4]:F3} samples={timings.Length}");
		}

		[Test]
		public void MidBuildCancellationStopsBeforePublishingAttachments()
		{
			var surface = Sheet(40, 32, Profile(4, 4));
			using var cancellation = new CancellationTokenSource();
			int checkpoints = 0;
			var work = new GeometryWork(cancellation.Token, () =>
			{
				if (++checkpoints == 8)
				{
					cancellation.Cancel();
				}
			});
			var centers = new PcgPointCloud();
			Assert.Throws<OperationCanceledException>(() => PanelGrid.Build(surface, Vector3.right, Vector2.one, Vector2.zero,
				0, 0.01f, 0.03f, centers, work));
			Assert.AreEqual(8, checkpoints);
			Assert.AreEqual(0, centers.Count);
		}

		[Test]
		public void InvalidGridAndNonPlanarInputFailBeforeGeneratingPanels()
		{
			var work = new GeometryWork();
			var source = Sheet(2, 2);
			var centers = new PcgPointCloud();
			GeometryMesh Run(Vector3 right, float step)
			{
				return PanelGrid.Build(source, right, Vector2.one * step, Vector2.zero, 0, 0, 0.1f, centers, work);
			}
			Assert.Throws<ArgumentException>(() => Run(Vector3.forward, 1));
			Assert.Throws<ArgumentException>(() => Run(Vector3.right, 0.001f));
			Assert.Throws<ArgumentException>(() => Run(Vector3.right, float.NaN));
			source.Vertices[0] += Vector3.forward;
			Assert.Throws<ArgumentException>(() => Run(Vector3.right, 1));
			Assert.AreEqual(0, centers.Count);
		}

		private static double TopArea(GeometryMesh mesh)
		{
			double sum = 0;
			var roles = mesh.Attributes.GetColumn<int>(GeometryMesh.Surface).Values;
			for (int i = 0; i < mesh.Count; i++)
			{
				if (roles[i] != (int)GeometrySurface.PanelTop)
				{
					continue;
				}
				var a = mesh.Vertices[mesh.Triangles[i * 3]];
				var b = mesh.Vertices[mesh.Triangles[i * 3 + 1]];
				var c = mesh.Vertices[mesh.Triangles[i * 3 + 2]];
				sum += Vector3.Cross(b - a, c - a).magnitude * 0.5;
			}
			return sum;
		}
	}
}

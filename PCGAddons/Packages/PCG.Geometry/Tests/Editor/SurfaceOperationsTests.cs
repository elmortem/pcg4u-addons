using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PCG.Points;
using PCG.Sweep;
using UnityEngine;

namespace PCG.Geometry.Tests
{
	public sealed class SurfaceOperationsTests
	{
		private static GeometryMesh Prism(float thickness = 0)
		{
			var profile = SweepProfileBuilder.Build(ProfileShape.Rectangle, 2f, 2f, 4, null, true, null);
			return ProfileSolids.Extrude(profile, 4f, thickness, 0f, 1, true, new GeometryWork());
		}

		[Test]
		public void SplitFacesAndSubdivideRetainFaceDataAndSurfaceArea()
		{
			var source = Prism();
			var work = new GeometryWork();
			for (int i = 0; i < source.Count; i++)
			{
				source.Attributes.Set("origin", i, i);
			}
			var split = FaceOperations.Select(source, (int)GeometrySurface.Cap, Vector3.forward, 0, 0, work);
			Assert.AreEqual(2, split.Selected.Count);
			Assert.AreEqual(10, split.Remainder.Count);
			var result = FaceOperations.Subdivide(split.Selected, 2, work);
			Assert.AreEqual(32, result.Count);
			Assert.AreEqual(25, result.Vertices.Length);
			Assert.AreEqual(result.Count, result.Attributes.Count);
			Assert.That(result.Attributes.GetColumn<int>("origin").Values.Distinct().Count(), Is.EqualTo(2));
			float area = 0;
			for (int i = 0; i < result.Triangles.Length; i += 3)
			{
				var a = result.Vertices[result.Triangles[i]];
				var b = result.Vertices[result.Triangles[i + 1]];
				var c = result.Vertices[result.Triangles[i + 2]];
				area += Vector3.Cross(b - a, c - a).z * 0.5f;
			}
			Assert.That(area, Is.EqualTo(4f).Within(1e-6f));
			Assert.Throws<ArgumentException>(() => FaceOperations.Subdivide(source, int.MaxValue, work));
		}

		[Test]
		public void DeformationKeepsTheFixedEndAndUVsAndRejectsFoldover()
		{
			var work = new GeometryWork();
			var source = FaceOperations.Subdivide(Prism(), 2, work);
			var before = source.GetContentHash();
			var pivot = new Vector3(0, 1, 0);
			var bent = GeometryDeformation.Apply(source, Vector3.forward, pivot, 0.7f, 45, Vector3.right,
				30, Vector3.right, work);
			var positions = new Dictionary<Vector3, Vector3>();
			for (int i = 0; i < source.Vertices.Length; i++)
			{
				var key = source.Vertices[i];
				if (key.z == -2f)
				{
					Assert.AreEqual(key, bent.Vertices[i]);
				}
				if (positions.TryGetValue(key, out var existing))
				{
					Assert.AreEqual(existing, bent.Vertices[i]);
				}
				positions[key] = bent.Vertices[i];
			}
			Assert.AreEqual(before, source.GetContentHash());
			Assert.AreNotEqual(before, bent.GetContentHash());
			CollectionAssert.AreEqual(source.Uvs, bent.Uvs);
			CollectionAssert.AreEqual(source.Triangles, bent.Triangles);
			Assert.Throws<ArgumentException>(() => GeometryDeformation.Apply(source, Vector3.forward, pivot,
				1, 0, Vector3.zero, 300f, Vector3.right, work));
		}

		[Test]
		public void BoxMappingHasNonzeroChartAreaAndCylinderUnwrapsAcrossSeam()
		{
			var work = new GeometryWork();
			var box = GeometryUvMapping.Map(Prism(), GeometryUvMode.Box, Vector3.zero, Vector2.one,
				0f, Vector2.zero, work);
			for (int i = 0; i < box.Triangles.Length; i += 3)
			{
				Assert.Greater(SectionMath.Cross(box.Uvs[box.Triangles[i]], box.Uvs[box.Triangles[i + 1]], box.Uvs[box.Triangles[i + 2]]), 0);
			}
			var line = SweepProfileBuilder.Build(ProfileShape.Custom, 0, 0, 0,
				new Vector2[] { new(1, 0), new(1, 1) }, false, null);
			var cylinder = ProfileSolids.Revolve(line, 0, 32, false, work);
			var result = GeometryUvMapping.Map(cylinder, GeometryUvMode.Cylinder, Vector3.zero, Vector2.one, 0f, Vector2.zero, work);
			for (int i = 0; i < result.Triangles.Length; i += 3)
			{
				for (int k = 0; k < 3; k++)
				{
					float a = result.Uvs[result.Triangles[i + k]].x;
					float b = result.Uvs[result.Triangles[i + (k + 1) % 3]].x;
					Assert.LessOrEqual(Math.Abs(a - b), 1f / 32f + 1e-5f);
				}
			}
		}

		[Test]
		public void CylindricalCapsKeepNonzeroUvAreaAtTheAxis()
		{
			var work = new GeometryWork();
			var line = SweepProfileBuilder.Build(ProfileShape.Custom, 0, 0, 0,
				new Vector2[] { new(1, 0), new(1, 1) }, false, null);
			var cylinder = ProfileSolids.Revolve(line, 0, 32, true, work);
			var result = GeometryUvMapping.Map(cylinder, GeometryUvMode.Cylinder, Vector3.zero, Vector2.one, 0f, Vector2.zero, work);
			for (int i = 0; i < result.Triangles.Length; i += 3)
			{
				var a = result.Uvs[result.Triangles[i]];
				var b = result.Uvs[result.Triangles[i + 1]];
				var c = result.Uvs[result.Triangles[i + 2]];
				Assert.Greater(Math.Abs(SectionMath.Cross(a, b, c)), 1e-6);
			}
		}

		[Test]
		public void PanelizationJoinsCoplanarTrianglesAndProvidesPlacementPoints()
		{
			var work = new GeometryWork();
			var face = FaceOperations.Select(Prism(), (int)GeometrySurface.Cap, Vector3.forward, 0, 0, work).Selected;
			var centers = new PcgPointCloud();
			var plate = GeometryPanels.Build(face, 71, 1, 0, 0.1f, 0.2f, 0, 0, centers, work);
			Assert.AreEqual(1, centers.Count);
			Assert.AreEqual(10, plate.Count);
			Assert.That(centers[0].Position.z, Is.EqualTo(2.2f).Within(1e-5f));
			Assert.That(centers[0].Normal.z, Is.EqualTo(1f).Within(1e-5f));
			Assert.That(centers.Attributes.GetColumn<float>("panelArea").Values[0], Is.EqualTo(1.9f * 1.9f).Within(1e-4f));
			Assert.AreEqual(plate.Count, plate.Attributes.Count);

			var first = new PcgPointCloud();
			var second = new PcgPointCloud();
			var a = GeometryPanels.Build(face, 79, 0.25f, 5, 0f, 0.2f, 0.3f, 0, first, work);
			var b = GeometryPanels.Build(face, 79, 0.25f, 5, 0f, 0.2f, 0.3f, 0, second, work);
			Assert.Greater(first.Count, 1);
			Assert.AreEqual(first.GetContentHash(), second.GetContentHash());
			Assert.AreEqual(a.GetContentHash(), b.GetContentHash());
			Assert.That(first.Attributes.GetColumn<float>("panelArea").Values.Sum(), Is.EqualTo(4f).Within(1e-4f));
			CollectionAssert.AreEquivalent(first.Attributes.GetColumn<int>("panelId").Values,
				a.Attributes.GetColumn<int>("panelId").Values.Distinct());
		}

		[Test]
		public void PanelizationDoesNotCoverAHoleInTheSource()
		{
			var work = new GeometryWork();
			var face = FaceOperations.Select(Prism(0.25f), (int)GeometrySurface.Cap, Vector3.forward, 0, 0, work).Selected;
			var points = new PcgPointCloud();
			GeometryPanels.Build(face, 2, 1, 0, 0, 0.01f, 0, 0, points, work);
			Assert.That(points.Attributes.GetColumn<float>("panelArea").Values.Sum(), Is.EqualTo(1.75f).Within(1e-4f));
			foreach (var center in points.Points)
			{
				Assert.IsTrue(Math.Abs(center.Position.x) >= 0.75f || Math.Abs(center.Position.y - 1) >= 0.75f);
			}
		}
	}
}

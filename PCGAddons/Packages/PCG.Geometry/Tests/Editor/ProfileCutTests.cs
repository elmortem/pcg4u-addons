using System;
using System.Linq;
using System.Threading;
using NUnit.Framework;
using PCG.Sweep;
using UnityEngine;

namespace PCG.Geometry.Tests
{
	public sealed class ProfileCutTests
	{
		private static SweepProfile Box(float x, float y, float w, float h)
		{
			var square = new Vector2[] { new(-0.5f, -0.5f), new(0.5f, -0.5f), new(0.5f, 0.5f), new(-0.5f, 0.5f) };
			return SectionMath.Profile(SectionMath.Build(null, square, true, new Vector2(w, h), 0,
				new Vector2(x, y), 0, 0, 1, new GeometryWork()));
		}

		[Test]
		public void ArcSupportsOpenLegsNegativeSweepAndFullTurnsWithoutDuplicateSeams()
		{
			var work = new GeometryWork();
			var arc = ArcProfile.Build(Vector2.zero, new Vector2(2, 1), 0, -180, 8, Vector2.up, false, 4, work);
			Assert.IsFalse(arc.Closed);
			Assert.AreEqual(4, arc.Station);
			Assert.AreEqual(11, arc.Count);
			Assert.AreEqual(arc.Count, arc.Attributes.Count);
			Assert.AreEqual(new Vector2(2, 1), arc.Points[0]);
			Assert.AreEqual(Vector2.down, arc.Points[5]);
			Assert.AreEqual(new Vector2(-2, 1), arc.Points[10]);
			CollectionAssert.AreEqual(arc.Points, SectionMath.Read(SectionMath.Profile(arc), work));

			var full = ArcProfile.Build(Vector2.left, Vector2.one, 90, -360, 12, Vector2.zero, false, 0, work);
			Assert.IsTrue(full.Closed);
			Assert.AreEqual(12, full.Count);
			Assert.AreEqual(new Vector2(-1, 1), full.Points[0]);
			Assert.Greater(SectionMath.Cross(full.Points[0], full.Points[1], full.Points[2]), 0);
			CollectionAssert.AreEqual(full.Points, SectionMath.Read(SectionMath.Profile(full), work));
		}

		[Test]
		public void TwoHolesAreWatertightWithCorrectVolumeOrientationAndIndependentRemovedParts()
		{
			var work = new GeometryWork();
			var arc = ArcProfile.Build(new Vector2(2, 0), Vector2.one, 0, 180, 16, Vector2.down, true, 0, work);
			var cutters = new[] { Box(-2, 0, 2, 3), SectionMath.Profile(arc) };
			var outline = Box(0, 0, 10, 6);
			int originalHash = outline.GetContentHash();
			var pair = ProfileCut.Apply(outline, cutters, 0.5f, work);
			double area = 6 + 2 + 8 * Math.Sin(Math.PI / 16);
			Assert.AreEqual((60 - area) / 2, ProfileGeometryTests.ClosedVolume(pair.Kept), 0.0001);
			Assert.AreEqual(area / 2, ProfileGeometryTests.ClosedVolume(pair.Removed), 0.0001);
			var surfaces = pair.Kept.Attributes.GetColumn<int>(GeometryMesh.Surface).Values;
			Assert.AreEqual((4 + arc.Count) * 2, surfaces.Count(x => x == (int)GeometrySurface.Interior));
			Assert.AreEqual(8, surfaces.Count(x => x == (int)GeometrySurface.Side));
			Assert.AreEqual(originalHash, outline.GetContentHash());
			var again = ProfileCut.Apply(outline, cutters, 0.5f, work);
			Assert.AreEqual(pair.Kept.GetContentHash(), again.Kept.GetContentHash());
			Assert.AreEqual(pair.Removed.GetContentHash(), again.Removed.GetContentHash());
		}

		[Test]
		public void OverlappingCuttersMakeOneThroughCutAcrossTheBoundary()
		{
			var work = new GeometryWork();
			var outline = Box(0, 0, 6, 4);
			var pair = ProfileCut.Apply(outline, new[] { Box(0, 1, 2, 3), Box(0, -1, 2, 3) }, 1, work);
			Assert.AreEqual(16, ProfileGeometryTests.ClosedVolume(pair.Kept), 1e-5);
			Assert.AreEqual(8, ProfileGeometryTests.ClosedVolume(pair.Removed), 1e-5);
			Assert.AreEqual(24, pair.Kept.Count);
			Assert.AreEqual(12, pair.Removed.Count);
			var none = ProfileCut.Apply(outline, Array.Empty<SweepProfile>(), 1, work);
			Assert.AreEqual(24, ProfileGeometryTests.ClosedVolume(none.Kept), 1e-5);
			Assert.AreEqual(0, none.Removed.Count);
			var all = ProfileCut.Apply(outline, new[] { outline }, 1, work);
			Assert.AreEqual(0, all.Kept.Count);
			Assert.AreEqual(24, ProfileGeometryTests.ClosedVolume(all.Removed), 1e-5);
		}

		[Test]
		public void ZeroDepthProducesAFrontFacingSheetWithARealOpening()
		{
			var pair = ProfileCut.Apply(Box(0, 0, 3, 4), new[] { Box(0, 0, 1, 2) }, 0, new GeometryWork());
			double area = 0;
			var sheet = pair.Kept;
			for (int i = 0; i < sheet.Triangles.Length; i += 3)
			{
				int a = sheet.Triangles[i];
				int b = sheet.Triangles[i + 1];
				int c = sheet.Triangles[i + 2];
				double signed = SectionMath.Cross(sheet.Uvs[a], sheet.Uvs[b], sheet.Uvs[c]);
				Assert.Greater(signed, 0);
				Assert.AreEqual((Vector3)sheet.Uvs[a], sheet.Vertices[a]);
				area += signed * 0.5;
			}
			Assert.AreEqual(10, area, 1e-5);
			Assert.AreEqual(2, pair.Removed.Count);
		}

		[Test]
		public void InvalidProfilesAndCancellationFailWithoutPartialGeometry()
		{
			var work = new GeometryWork();
			GeometrySection Arc(float sweep, int n, Vector2 extension, GeometryWork run)
			{
				return ArcProfile.Build(Vector2.zero, Vector2.one, 0, sweep, n, extension, false, 0, run);
			}
			var profile = Box(0, 0, 4, 4);
			var empty = Array.Empty<SweepProfile>();
			var open = SectionMath.Profile(Arc(90, 3, Vector2.zero, work));
			Assert.AreEqual(0, ProfileCut.Apply(null, empty, 1, work).Kept.Count);
			Assert.Throws<ArgumentException>(() => ProfileCut.Apply(profile, new[] { open }, 1, work));
			Assert.Throws<ArgumentException>(() => ProfileCut.Apply(profile, empty, float.NaN, work));
			Assert.Throws<ArgumentException>(() => Arc(0, 8, Vector2.zero, work));
			Assert.Throws<ArgumentException>(() => Arc(360, 8, Vector2.down, work));
			Assert.Throws<ArgumentException>(() => Arc(360, 2, Vector2.zero, work));
			Assert.Throws<ArgumentException>(() => Arc(90, int.MaxValue, Vector2.zero, work));
			Assert.Throws<OperationCanceledException>(() =>
				Arc(90, 8, Vector2.zero, new GeometryWork(new CancellationToken(true))));
			using var cancel = new CancellationTokenSource();
			Assert.Throws<OperationCanceledException>(() =>
				ProfileCut.Apply(profile, empty, 1, new GeometryWork(cancel.Token, cancel.Cancel)));
		}
	}
}

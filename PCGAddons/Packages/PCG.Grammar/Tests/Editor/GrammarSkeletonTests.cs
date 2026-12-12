using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using NUnit.Framework;
using PCG.Geometry;
using PCG.Polygons;
using Unity.Mathematics;
using UnityEngine;

namespace PCG.Grammar.Tests
{
	public sealed class GrammarSkeletonTests
	{
		internal static Polygon2D Region(params float[] points)
		{
			var ring = new float2[points.Length / 2];
			for (int i = 0; i < ring.Length; i++)
			{
				ring[i] = new float2(points[2 * i], points[2 * i + 1]);
			}
			return new Polygon2D { Outer = ring };
		}

		private static IEnumerable<TestCaseData> Footprints()
		{
			yield return Case("Square", 16, 0, 0, 4, 0, 4, 4, 0, 4);
			yield return Case("Rectangle", 24, 0, 0, 8, 0, 8, 3, 0, 3);
			yield return Case("Clockwise", 24, 0, 0, 0, 3, 8, 3, 8, 0);
			yield return Case("RepeatedClosure", 24, 0, 0, 8, 0, 8, 3, 0, 3, 0, 0);
			yield return Case("Collinear", 24, 0, 0, 4, 0, 8, 0, 8, 3, 0, 3);
			yield return Case("Triangle", 6, 0, 0, 4, 0, 0, 3);
			yield return Case("Trapezoid", 24, 0, 0, 8, 0, 6, 4, 2, 4);
			yield return Case("L", 20, 0, 0, 6, 0, 6, 2, 2, 2, 2, 6, 0, 6);
			yield return Case("UnequalL", 27, 0, 0, 6, 0, 6, 2, 3, 2, 3, 7, 0, 7);
			yield return Case("U", 40, 0, 0, 8, 0, 8, 8, 6, 8, 6, 2, 2, 2, 2, 8, 0, 8);
			yield return Case("Comb", 50, 0, 0, 10, 0, 10, 7, 8, 7, 8, 2, 6, 2, 6, 7, 4, 7, 4, 2, 2, 2, 2, 7, 0, 7);
			yield return Case("Split", 76, 0, 0, 6, 0, 6, 2, 8, 2, 8, 0, 14, 0, 14, 6, 8, 6, 8, 4, 6, 4, 6, 6, 0, 6);
			yield return Case("Translated", 24, -300, 64, -292, 64, -292, 67, -300, 67);
			yield return Case("Diagonal", 32, 0, 4, 4, 0, 8, 4, 4, 8);
			yield return Case("Reentrant", 48, 0, 0, 8, 0, 8, 7, 6, 7, 4, 3, 2, 7, 0, 7);

			TestCaseData Case(string name, double area, params float[] points)
			{
				return new TestCaseData(points, area).SetName("SkeletonCoverage_" + name);
			}
		}

		[TestCaseSource(nameof(Footprints))]
		public void SolverAndTrianglesCoverTheInputExactly(float[] points, double area)
		{
			Check(Region(points), area);
		}

		[TestCase(false)]
		[TestCase(true)]
		public void HoleFrontMeetsOuterFrontWithoutCoveringTheOpening(bool reverse)
		{
			var p = Region(0, 0, 10, 0, 10, 10, 0, 10);
			var hole = Region(2, 2, 8, 2, 8, 8, 2, 8).Outer;
			if (reverse)
			{
				Array.Reverse(hole);
			}
			p.Holes.Add(hole);
			var solution = Check(p, 64);
			Assert.AreEqual(1, solution.Peak, 1e-6);
			Assert.AreEqual(4, solution.Arcs.Count(arc => arc.Role == GrammarArcRole.Valley));
		}

		[Test]
		public void OffsetHoleJoinsTheOuterRingAndContinues()
		{
			var p = Region(0, 0, 12, 0, 12, 10, 0, 10);
			p.Holes.Add(Region(2, 3, 5, 3, 5, 6, 2, 6).Outer);
			var solution = Check(p, 111);
			Assert.AreEqual(3.5, solution.Peak, 1e-6);
		}

		[Test]
		public void HipRidgeStopsBeforeTheShortEnds()
		{
			var solution = new GrammarSkeleton(Region(0, 0, 9, 0, 9, 4, 0, 4));
			var ridge = solution.Arcs.Single(arc => arc.Role == GrammarArcRole.Ridge);
			Assert.AreEqual(2, solution.Peak, 1e-8);
			Assert.AreEqual(5, math.distance(ridge.A, ridge.B), 1e-8);
			Assert.AreEqual(4, solution.Arcs.Count(arc => arc.Role == GrammarArcRole.Hip));
		}

		[TestCase(false)]
		[TestCase(true)]
		public void FixedEdgesExtendTheRidgeToBothEnds(bool explicitEdges)
		{
			var region = Region(0, 0, 9, 0, 9, 4, 0, 4);
			region.SetEdge("gable", 1, true);
			region.SetEdge("gable", 3, true);
			var mode = explicitEdges ? GrammarRoofMode.GableEdges : GrammarRoofMode.GableRectangle;
			var solution = new GrammarSkeleton(region, mode);
			Assert.AreEqual(2, solution.Peak, 1e-8);
			Assert.AreEqual(36, solution.ProjectedArea, 1e-8);
			var ridge = solution.Arcs.Single(arc => arc.Role == GrammarArcRole.Ridge);
			Assert.AreEqual(9, math.distance(ridge.A, ridge.B), 1e-8);
			Assert.AreEqual(2, solution.Patches.Count(patch => patch.Gable));
			Assert.AreEqual(4, solution.Arcs.Count(arc => arc.Role == GrammarArcRole.Gable));
			var builder = new GrammarRoofMesh();
			builder.Append(solution, 3, 5, 45, 0.1f, 1, true);
			var mesh = builder.Finish();
			var tags = mesh.Attributes.GetColumn<int>(GeometryMesh.Surface).Values;
			Assert.IsTrue(tags.Contains((int)GeometrySurface.Cap));
			Assert.IsTrue(tags.Contains((int)GeometrySurface.Interior));
			Assert.IsTrue(tags.Contains((int)GeometrySurface.Bevel));
			Assert.AreEqual(7, mesh.Vertices.Max(point => point.y), 1e-5);
			Assert.AreEqual(4.9, mesh.Vertices.Min(point => point.y), 1e-5);
		}

		[Test]
		public void RejectsInvalidFootprintsAndUnsupportedGables()
		{
			var invalid = Region(0, 0, 7, 6, 0, 5, 6, 0);
			Assert.Throws<ArgumentException>(() => new GrammarSkeleton(invalid));
			var triangle = Region(0, 0, 4, 0, 0, 3);
			Assert.Throws<ArgumentException>(() => new GrammarSkeleton(triangle, GrammarRoofMode.GableRectangle));
			Assert.Throws<ArgumentException>(() => new GrammarSkeleton(triangle, GrammarRoofMode.GableEdges));
			triangle.Holes.Add(Region(5, 0, 7, 0, 7, 1).Outer);
			Assert.Throws<ArgumentException>(() => new GrammarSkeleton(triangle));
			var touching = Region(0, 0, 6, 0, 6, 6, 0, 6);
			touching.Holes.Add(Region(0, 0, 3, 1, 1, 3).Outer);
			Assert.Throws<ArgumentException>(() => new GrammarSkeleton(touching));
			var adjacent = Region(0, 0, 6, 0, 6, 6, 0, 6);
			adjacent.SetEdge("gable", 0, true);
			adjacent.SetEdge("gable", 1, true);
			Assert.Throws<ArgumentException>(() => new GrammarSkeleton(adjacent, GrammarRoofMode.GableEdges));
		}

		[Test]
		public void CancellationStopsBeforePublishingGeometry()
		{
			var region = Region(0, 0, 8, 0, 8, 3, 0, 3);
			var token = new CancellationToken(true);
			Assert.Throws<OperationCanceledException>(() => new GrammarSkeleton(region, ct: token));
			var solution = new GrammarSkeleton(region);
			var builder = new GrammarRoofMesh();
			Assert.Throws<OperationCanceledException>(() => builder.Append(solution, 1, 0, 30, 0, 1, false, token));
			Assert.AreEqual(0, builder.Finish().Count);
		}

		private static GrammarSkeleton Check(Polygon2D region, double expectedArea)
		{
			int before = region.GetContentHash();
			var solution = new GrammarSkeleton(region);
			Assert.AreEqual(before, region.GetContentHash());
			Assert.AreEqual(expectedArea, solution.FootprintArea, 1e-5);
			Assert.AreEqual(expectedArea, solution.ProjectedArea, 1e-5);
			var builder = new GrammarRoofMesh();
			builder.Append(solution, 12, 3, 30, 0, 1, false);
			var mesh = builder.Finish();
			Assert.IsTrue(mesh.Count > 0);
			Assert.AreEqual(mesh.Count, mesh.Attributes.Count);
			Assert.AreEqual(mesh.Vertices.Length, mesh.Uvs.Length);
			double area = 0;
			for (int i = 0; i < mesh.Count; i++)
			{
				var a = mesh.Vertices[mesh.Triangles[i * 3]];
				var b = mesh.Vertices[mesh.Triangles[i * 3 + 1]];
				var c = mesh.Vertices[mesh.Triangles[i * 3 + 2]];
				var normal = Vector3.Cross(b - a, c - a);
				Assert.Greater(normal.y, 0);
				Assert.AreEqual(12, mesh.Attributes.Get<int>("regionIndex", i));
				Assert.IsTrue(region.Contains(new float2((a.x + b.x + c.x) / 3, (a.z + b.z + c.z) / 3)));
				area += normal.y * 0.5;
			}
			Assert.AreEqual(expectedArea, area, 1e-4);
			return solution;
		}
	}
}

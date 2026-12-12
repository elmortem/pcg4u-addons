using System;
using System.Linq;
using System.Threading;
using NUnit.Framework;
using UnityEngine;

namespace PCG.Geometry.Tests
{
	public sealed class ShapeArraysTests
	{
		private static ShapeGrid Shape(SolidShape type = SolidShape.Box)
		{
			return new ShapeGrid
			{
				Shape = type,
				Size = new Vector3(2, 3, 4),
				Center = new Vector3(1, 2, -3),
				Surface = 37
			};
		}

		private static GeometryMesh Build(ShapeGrid shape, int seed = 5)
		{
			return ShapeArrays.Build(new[] { shape }, 1, seed, 12, new GeometryWork());
		}

		[TestCase(SolidShape.Box, 12, 24)]
		[TestCase(SolidShape.Gable, 8, 12)]
		[TestCase(SolidShape.Wedge, 8, 12)]
		[TestCase(SolidShape.Cylinder, 48, 18)]
		[TestCase(SolidShape.Cone, 24, 6)]
		[TestCase(SolidShape.Oval, 120, 11.19615242)]
		[TestCase(SolidShape.Rock, 120, 0)]
		public void SolidsAreClosedWithOutwardWindingAndValidTextureFaces(SolidShape type, int count, double volume)
		{
			var shape = Shape(type);
			shape.Rotation = new Vector3(17, 33, 9);
			var mesh = Build(shape);
			Assert.AreEqual(count, mesh.Count);
			double actual = ProfileGeometryTests.ClosedVolume(mesh);
			Assert.Greater(actual, 0);
			if (volume > 0)
			{
				Assert.AreEqual(volume, actual, 1e-4);
			}
			var interior = type switch
			{
				SolidShape.Gable => new Vector3(0, -.5f, 0),
				SolidShape.Wedge => new Vector3(1f / 3, -.5f, 0),
				SolidShape.Cone => new Vector3(0, -.75f, 0),
				_ => Vector3.zero
			};
			interior = shape.Center + Quaternion.Euler(shape.Rotation) * interior;
			for (int i = 0; i < count; i++)
			{
				var normal = CheckFace(mesh, i, shape.Surface);
				var corner = mesh.Vertices[mesh.Triangles[3 * i]];
				Assert.Greater(Vector3.Dot(normal, corner - interior), 0, $"Face {i} points inward.");
			}
		}

		private static Vector3 CheckFace(GeometryMesh mesh, int face, int surface)
		{
			int a = mesh.Triangles[3 * face];
			int b = mesh.Triangles[3 * face + 1];
			int c = mesh.Triangles[3 * face + 2];
			Assert.AreEqual(surface, mesh.Attributes.GetColumn<int>(GeometryMesh.Surface).Values[face]);
			var ab = mesh.Uvs[b] - mesh.Uvs[a];
			var ac = mesh.Uvs[c] - mesh.Uvs[a];
			float area = Mathf.Abs(ab.x * ac.y - ab.y * ac.x);
			Assert.IsTrue(area > 1e-6f && area < float.PositiveInfinity, $"Invalid UVs on face {face}.");
			var normal = Vector3.Cross(mesh.Vertices[b] - mesh.Vertices[a], mesh.Vertices[c] - mesh.Vertices[a]);
			Assert.Greater(normal.sqrMagnitude, 0);
			return normal;
		}

		[Test]
		public void CardUsesOneQuadAndTheFullTexture()
		{
			var mesh = Build(Shape(SolidShape.Card));
			Assert.AreEqual(2, mesh.Count);
			Assert.AreEqual(4, mesh.Vertices.Length);
			CollectionAssert.AreEquivalent(new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up }, mesh.Uvs);
		}

		[Test]
		public void BladeHasOneRidgeAndTwoConsistentlyOrientedTriangles()
		{
			var shape = Shape(SolidShape.Blade);
			var mesh = Build(shape);
			Assert.AreEqual(2, mesh.Count);
			Assert.AreEqual(4, mesh.Vertices.Distinct().Count());
			Assert.Greater(Vector3.Dot(CheckFace(mesh, 0, shape.Surface), CheckFace(mesh, 1, shape.Surface)), 0);
		}

		[Test]
		public void ArraysScaleCentersAndStepsWithoutRotatingTheGridOrMixingSlots()
		{
			var grid = Shape();
			grid.Columns = 3;
			grid.Rows = 2;
			grid.ColumnStep = new Vector3(4, 1, 0);
			grid.RowStep = new Vector3(-1, 0, 8);
			grid.Rotation = new Vector3(0, 0, 90);
			var other = Shape(SolidShape.Wedge);
			other.Surface = 71;
			var mesh = ShapeArrays.Build(new[] { grid, other }, 2, 3, 12, new GeometryWork());
			Assert.AreEqual(80, mesh.Count);
			for (int i = 0; i < 6; i++)
			{
				var bounds = BoxBounds(mesh, i);
				var center = 2 * (grid.Center + grid.ColumnStep * (i % 3) + grid.RowStep * (i / 3));
				Assert.Less(Vector3.Distance(center, bounds.center), 1e-5f);
				Assert.Less(Vector3.Distance(new Vector3(6, 4, 8), bounds.size), 1e-5f);
			}
			for (int i = 0; i < mesh.Count; i++)
			{
				CheckFace(mesh, i, i < 72 ? grid.Surface : other.Surface);
			}
			for (int i = 0; i < 72 * 3; i += 3)
			{
				for (int edge = 0; edge < 3; edge++)
				{
					int a = mesh.Triangles[i + edge];
					int b = mesh.Triangles[i + (edge + 1) % 3];
					Assert.AreEqual(Vector3.Distance(mesh.Vertices[a], mesh.Vertices[b]),
						Vector2.Distance(mesh.Uvs[a], mesh.Uvs[b]), 1e-5f);
				}
			}
		}

		private static Bounds BoxBounds(GeometryMesh mesh, int index)
		{
			int start = index * 36;
			var bounds = new Bounds(mesh.Vertices[mesh.Triangles[start]], Vector3.zero);
			for (int i = start; i < start + 36; i++)
			{
				bounds.Encapsulate(mesh.Vertices[mesh.Triangles[i]]);
			}
			return bounds;
		}

		[TestCase(SolidShape.Box, .25f)]
		[TestCase(SolidShape.Rock, 0f)]
		public void SeedReproducesSizeVariationAndRockRelief(SolidShape type, float variation)
		{
			var shape = Shape(type);
			shape.Columns = 4;
			shape.ColumnStep = new Vector3(6, 0, 0);
			shape.Variation = variation;
			var a = Build(shape, 13);
			var b = Build(shape, 13);
			var c = Build(shape, 17);
			CollectionAssert.AreEqual(a.Vertices, b.Vertices);
			CollectionAssert.AreEqual(a.Uvs, b.Uvs);
			CollectionAssert.AreEqual(a.Triangles, c.Triangles);
			CollectionAssert.AreNotEqual(a.Vertices, c.Vertices);
			if (type == SolidShape.Box)
			{
				for (int i = 0; i < shape.Columns; i++)
				{
					var bounds = BoxBounds(a, i);
					Assert.Less(Vector3.Distance(shape.Center + i * shape.ColumnStep, bounds.center), 1e-5f);
					float factor = bounds.size.y / shape.Size.y;
					Assert.That(factor, Is.InRange(1 - variation, 1 + variation));
					Assert.Less(Vector3.Distance(shape.Size * factor, bounds.size), 1e-5f);
				}
				Assert.AreNotEqual(BoxBounds(a, 0).size.y, BoxBounds(a, 1).size.y);
				shape.Variation = 0;
				CollectionAssert.AreEqual(Build(shape, 13).Vertices, Build(shape, 17).Vertices);
			}
		}

		[Test]
		public void EmptyArrayProducesAnEmptyMeshAndZeroRepeatsProduceOneCopy()
		{
			var mesh = ShapeArrays.Build(Array.Empty<ShapeGrid>(), 1, 0, 3, new GeometryWork());
			Assert.AreEqual(0, mesh.Count);
			Assert.IsEmpty(mesh.Vertices);
			Assert.AreEqual(0, mesh.Attributes.Count);
			Assert.AreEqual(12, Build(Shape()).Count);
		}

		[TestCase(0f, 12)]
		[TestCase(-1f, 12)]
		[TestCase(1f, 2)]
		[TestCase(1f, 257)]
		public void InvalidScaleAndSegmentCountsFail(float scale, int sides)
		{
			Assert.Throws<ArgumentException>(() => ShapeArrays.Build(new[] { Shape() }, scale, 0, sides, new GeometryWork()));
		}

		[Test]
		public void InvalidRowsFailBeforeAllocatingExcessiveGeometry()
		{
			Assert.Throws<ArgumentOutOfRangeException>(() => Build(Shape((SolidShape)99)));
			var grid = Shape();
			grid.Size.y = 0;
			Assert.Throws<ArgumentException>(() => Build(grid));
			grid = Shape();
			grid.Surface = -1;
			Assert.Throws<ArgumentException>(() => Build(grid));
			grid = Shape();
			grid.Variation = 1;
			Assert.Throws<ArgumentException>(() => Build(grid));
			grid.Variation = -.1f;
			Assert.Throws<ArgumentException>(() => Build(grid));
			grid = Shape();
			grid.Rows = -1;
			Assert.Throws<ArgumentException>(() => Build(grid));
			grid.Rows = int.MaxValue;
			grid.Columns = int.MaxValue;
			Assert.Throws<ArgumentException>(() => Build(grid));
		}

		[Test]
		public void CancellationIsCheckedBeforeAndDuringExpansion()
		{
			var grid = Shape();
			grid.Columns = 512;
			var input = new[] { grid };
			var canceled = new GeometryWork(new CancellationToken(true));
			Assert.Throws<OperationCanceledException>(() => ShapeArrays.Build(input, 1, 0, 12, canceled));
			using var source = new CancellationTokenSource();
			int checkpoints = 0;
			var work = new GeometryWork(source.Token, () =>
			{
				if (++checkpoints == 3)
				{
					source.Cancel();
				}
			});
			Assert.Throws<OperationCanceledException>(() => ShapeArrays.Build(input, 1, 0, 12, work));
			Assert.AreEqual(3, checkpoints);
			Assert.AreEqual(grid, input[0]);
		}
	}
}

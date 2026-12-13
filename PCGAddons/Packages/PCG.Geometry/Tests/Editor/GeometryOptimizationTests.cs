using System;
using System.Linq;
using System.Threading;
using NUnit.Framework;
using UnityEngine;

namespace PCG.Geometry.Tests
{
	public sealed class GeometryOptimizationTests
	{
		private static GeometryMesh Pair()
		{
			var mesh = new GeometryMesh
			{
				Vertices = new[] { Vector3.zero, Vector3.right, Vector3.up, Vector3.right, new Vector3(1, 1), Vector3.up, Vector3.one },
				Uvs = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.right, Vector2.one, Vector2.up, Vector2.one },
				Triangles = new[] { 0, 1, 2, 2, 2, 0, 3, 4, 5, 4, 5, 3 }
			};
			mesh.Attributes.EnsureCount(4);
			for (int i = 0; i < mesh.Count; i++)
			{
				mesh.Attributes.Set(GeometryMesh.Surface, i, i < 2 ? 6 : 7);
				mesh.Attributes.Set("source", i, i);
			}
			return mesh;
		}

		private static GeometryMesh Optimize(GeometryMesh mesh, bool smooth = false, params GeometryAtlasSlot[] slots)
		{
			return GeometryOptimization.Build(mesh, true, smooth, true, slots, 2, 1, .1f, new GeometryWork());
		}

		[Test]
		public void WeldCompactsFacesAndPreservesTheFirstAttributes()
		{
			var mesh = Pair();
			int hash = mesh.GetContentHash();
			var result = Optimize(mesh);
			Assert.AreEqual(hash, mesh.GetContentHash());
			Assert.AreEqual(4, result.Vertices.Length);
			Assert.AreEqual(2, result.Count);
			Assert.AreEqual(2, result.Attributes.Count);
			Assert.AreEqual(2, result.Attributes.Get<int>("source", 1));
			Assert.AreEqual(7, result.Attributes.Get<int>(GeometryMesh.Surface, 1));
			CollectionAssert.AreEqual(new[] { 0, 1, 2, 1, 3, 2 }, result.Triangles);
		}

		[Test]
		public void AtlasSplitsTheSharedBoundaryButUsesOneSurface()
		{
			var mesh = Pair();
			var slots = new[] { new GeometryAtlasSlot { Source = 6 }, new GeometryAtlasSlot { Source = 7, Tile = 1 } };
			var shared = Optimize(mesh);
			var result = Optimize(shared, false, slots);
			Assert.AreEqual(6, result.Vertices.Length);
			Assert.IsTrue(result.Uvs.Take(3).All(uv => uv.x >= .049f && uv.x <= .451f));
			Assert.IsTrue(result.Uvs.Skip(3).All(uv => uv.x >= .549f && uv.x <= .951f));
			Assert.IsTrue(result.Attributes.GetColumn<int>(GeometryMesh.Surface).Values.All(v => v == 0));
			Assert.AreEqual(2, result.Attributes.Get<int>("source", 1));
		}

		[Test]
		public void PreserveHardEdgesAndUvSeamsUnlessRequested()
		{
			var mesh = Pair();
			mesh.Vertices[4] += Vector3.forward;
			Assert.AreEqual(6, Optimize(mesh).Vertices.Length);
			Assert.AreEqual(4, Optimize(mesh, true).Vertices.Length);
			mesh.Uvs[3] = new Vector2(12, 1);
			Assert.AreEqual(5, Optimize(mesh, true).Vertices.Length);
			var slot = new GeometryAtlasSlot { Source = 7, Target = 1, Tile = 1 };
			Assert.Throws<ArgumentException>(() => Optimize(mesh, true, slot));
			slot.Fit = true;
			Assert.IsTrue(Optimize(mesh, true, slot).Uvs.Skip(3).All(u => u.x <= 1));
			slot.Tile = -1;
			var same = Optimize(mesh, true, slot);
			Assert.IsTrue(same.Uvs.Any(u => u.x == 12));
			Assert.AreEqual(1, same.Attributes.Get<int>(GeometryMesh.Surface, 1));
		}

		[Test]
		public void InvalidOrCancelledRequestsDoNotPublish()
		{
			Assert.IsEmpty(Optimize(null).Vertices);
			Assert.Throws<ArgumentException>(() => Optimize(Pair(), false, new GeometryAtlasSlot { Tile = 2 }));
			Assert.Throws<ArgumentException>(() => Optimize(Pair(), false, new GeometryAtlasSlot(), new GeometryAtlasSlot()));
			Assert.Throws<OperationCanceledException>(() => GeometryOptimization.Build(Pair(), true, false, false,
				Array.Empty<GeometryAtlasSlot>(), 1, 1, 0, new GeometryWork(new CancellationToken(true))));
		}

		private static GeometryMesh Generate(int seed, int count, RadialBand band)
		{
			return RadialProfiles.Build(seed, count, Vector3.zero, .1f, 1, .2f, .1f, .25f, 1, new[] { band }, new GeometryWork());
		}

		[Test]
		public void RadialStripsShareRingsWithoutLosingTipOrSeams()
		{
			var band = new RadialBand { To = 1, Steps = 4, Width = .1f, Surface = 4, Variants = 3 };
			var source = Generate(17, 7, band);
			Assert.AreEqual(49, source.Count);
			Assert.AreEqual(source.GetContentHash(), Generate(17, 7, band).GetContentHash());
			Assert.AreNotEqual(source.GetContentHash(), Generate(18, 7, band).GetContentHash());
			CollectionAssert.AreEqual(source.Vertices, Generate(17, 10, band).Vertices.Take(source.Vertices.Length));
			var result = Optimize(source, true);
			Assert.AreEqual(7 * 9, result.Vertices.Length);
			Assert.AreEqual(source.Count, result.Count);
			Assert.IsTrue(result.Uvs.All(uv => uv.x >= 0 && uv.x <= 1 && uv.y >= 0 && uv.y <= 1));
			Assert.IsTrue(result.Attributes.GetColumn<int>(GeometryMesh.Surface).Values.All(s => s >= 4 && s <= 6));
		}

		[Test]
		public void CappedTubesPointOutwardAndRespectBudget()
		{
			var band = new RadialBand { To = 1, Steps = 4, Sides = 6, Width = .1f, TipWidth = .081f, Caps = true };
			var source = RadialProfiles.Build(1, 1, Vector3.zero, 0, 1, 0, 0, 0, 1, new[] { band }, new GeometryWork());
			Assert.AreEqual(60, source.Count);
			for (int i = 0; i < source.Triangles.Length; i += 3)
			{
				var a = source.Vertices[source.Triangles[i]];
				var b = source.Vertices[source.Triangles[i + 1]];
				var c = source.Vertices[source.Triangles[i + 2]];
				Assert.Greater(Vector3.Dot(Vector3.Cross(b - a, c - a), a - Vector3.up * .5f), 0);
			}
			Assert.Throws<ArgumentException>(() => Generate(42, int.MaxValue, band));
			band.Sides = 2;
			Assert.Throws<ArgumentException>(() => Generate(24, 1, band));
			Assert.Throws<OperationCanceledException>(() => RadialProfiles.Build(0, 1, Vector3.zero, 0, 1, 0, 0, 0, 1,
				new[] { band }, new GeometryWork(new CancellationToken(true))));
		}
	}
}

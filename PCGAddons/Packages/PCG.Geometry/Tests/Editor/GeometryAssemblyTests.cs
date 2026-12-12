using System;
using System.Linq;
using System.Threading;
using NUnit.Framework;
using PCG.Points;
using Unity.Mathematics;
using UnityEngine;

namespace PCG.Geometry.Tests
{
	public sealed class GeometryAssemblyTests
	{
		private static GeometryMesh Square(float size = 1f, float height = 0f, bool slope = false)
		{
			var mesh = new GeometryMesh
			{
				Vertices = new[]
				{
					Corner(-size, -size), Corner(size, -size), Corner(size, size), Corner(-size, size)
				},
				Uvs = new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up },
				Triangles = new[] { 0, 1, 2, 0, 2, 3 }
			};
			mesh.Attributes.EnsureCount(2);
			mesh.Attributes.Set("source", 0, 31);
			mesh.Attributes.Set("source", 1, 72);
			return mesh;

			Vector3 Corner(float x, float y)
			{
				return new Vector3(x, y, height + (slope ? x * 0.5f + y * 0.25f : 0f));
			}
		}

		private static GeometryMesh Solid(GeometryWork work)
		{
			var section = SectionMath.Build(null, new Vector2[] { new(-1, -1), new(1, -1), new(1, 1), new(-1, 1) },
				true, Vector2.one, 0, Vector2.zero, 0, 0, 1, work);
			return ProfileSolids.Extrude(SectionMath.Profile(section), 0.5f, 0, 0, 1, true, work);
		}

		[Test]
		public void SplitReusesSharedIntersectionsAndInterpolatesUVsOnBothSides()
		{
			var source = Square();
			int original = source.GetContentHash();
			var pair = GeometrySplit.Apply(source, Vector3.zero, Vector3.right, new GeometryWork());
			Check(pair.Positive, 1);
			Check(pair.Negative, -1);
			Assert.AreEqual(original, source.GetContentHash());

			void Check(GeometryMesh mesh, int sign)
			{
				Assert.AreEqual(3, mesh.Count);
				Assert.AreEqual(5, mesh.Vertices.Length);
				Assert.AreEqual(3, mesh.Attributes.Count);
				CollectionAssert.AreEquivalent(new[] { 31, 72 }, mesh.Attributes.GetColumn<int>("source").Values.Distinct());
				for (int i = 0; i < mesh.Vertices.Length; i++)
				{
					Vector2 xy = mesh.Vertices[i];
					Assert.GreaterOrEqual(sign * xy.x, 0f);
					Assert.AreEqual((xy + Vector2.one) * 0.5f, mesh.Uvs[i]);
				}
				float area = 0;
				for (int i = 0; i < mesh.Triangles.Length; i += 3)
				{
					var a = mesh.Vertices[mesh.Triangles[i]];
					var b = mesh.Vertices[mesh.Triangles[i + 1]];
					var c = mesh.Vertices[mesh.Triangles[i + 2]];
					float cross = Vector3.Cross(b - a, c - a).z;
					Assert.Greater(cross, 0);
					area += cross * 0.5f;
				}
				Assert.AreEqual(2f, area);
			}
		}

		[Test]
		public void PlaneThroughAnEdgeOrAnEntireFaceDoesNotDuplicateFaces()
		{
			var work = new GeometryWork();
			var mesh = Square();
			var diagonal = GeometrySplit.Apply(mesh, Vector3.zero, new Vector3(1, -1, 0), work);
			Assert.AreEqual(1, diagonal.Positive.Count);
			Assert.AreEqual(1, diagonal.Negative.Count);
			Assert.AreEqual(31, diagonal.Positive.Attributes.GetColumn<int>("source").Values[0]);
			Assert.AreEqual(72, diagonal.Negative.Attributes.GetColumn<int>("source").Values[0]);
			var coplanar = GeometrySplit.Apply(mesh, Vector3.zero, Vector3.forward, work);
			Assert.AreEqual(2, coplanar.Positive.Count);
			Assert.AreEqual(0, coplanar.Negative.Count);
			var edge = GeometrySplit.Apply(mesh, Vector3.right, Vector3.right, work);
			Assert.IsEmpty(edge.Positive.Vertices);
			Assert.AreEqual(2, edge.Negative.Count);
		}

		[Test]
		public void NonWeldedUVSeamsRemainSeparateAfterClipping()
		{
			var source = Square();
			source.Vertices = source.Triangles.Select(i => source.Vertices[i]).ToArray();
			source.Uvs = source.Triangles.Select((i, j) => source.Uvs[i] + (j < 3 ? Vector2.zero : Vector2.one)).ToArray();
			source.Triangles = new[] { 0, 1, 2, 3, 4, 5 };
			var pair = GeometrySplit.Apply(source, Vector3.zero, Vector3.right, new GeometryWork());
			foreach (var mesh in new[] { pair.Positive, pair.Negative })
			{
				var centerUvs = mesh.Uvs.Where((uv, index) => mesh.Vertices[index] == Vector3.zero);
				CollectionAssert.AreEquivalent(new[] { Vector2.one * 0.5f, Vector2.one * 1.5f }, centerUvs);
			}
		}

		[Test]
		public void IndexedProjectionChoosesTheOuterLayerAndRetainsThicknessAndSeams()
		{
			var work = new GeometryWork();
			var source = FaceOperations.Subdivide(Solid(work), 2, work);
			var support = GeometryOperations.Merge(new[]
			{
				Square(2, -3), FaceOperations.Subdivide(Square(2, 3, true), 4, work)
			}, work);
			int original = source.GetContentHash();
			int target = support.GetContentHash();
			var up = GeometryConform.Apply(source, support, Vector3.forward, Vector3.back * 0.25f, 0.125f, 1, false, work);
			var down = GeometryConform.Apply(source, support, Vector3.back, Vector3.zero, 0, 0.5f, false, work);
			for (int i = 0; i < source.Vertices.Length; i++)
			{
				var p = source.Vertices[i];
				Assert.AreEqual(p.z + 3.375f + p.x * 0.5f + p.y * 0.25f, up.Vertices[i].z, 1e-5f);
				Assert.AreEqual(p.z - 1.5f, down.Vertices[i].z, 1e-5f);
			}
			Assert.AreEqual(2, ProfileGeometryTests.ClosedVolume(up), 1e-5);
			Assert.AreEqual(original, source.GetContentHash());
			Assert.AreEqual(target, support.GetContentHash());
			CollectionAssert.AreEqual(source.Uvs, up.Uvs);
			CollectionAssert.AreEqual(source.Triangles, up.Triangles);
			Assert.AreEqual(source.Attributes.GetContentHash(), up.Attributes.GetContentHash());
		}

		[Test]
		public void ProjectionHandlesPartialCoverageAndAnArbitraryAxis()
		{
			var work = new GeometryWork();
			var source = Square();
			var target = Square(0.5f, 1);
			Assert.Throws<ArgumentException>(() => GeometryConform.Apply(source, target, Vector3.forward, Vector3.zero, 0, 1, false, work));
			var unchanged = GeometryConform.Apply(source, target, Vector3.forward, Vector3.zero, 0, 1, true, work);
			Assert.AreEqual(source.GetContentHash(), unchanged.GetContentHash());
			var rotation = Quaternion.Euler(20, -35, 5);
			var a = GeometryOperations.Transform(source, Vector3.zero, rotation, Vector3.one, Vector3.zero, work);
			var b = GeometryOperations.Transform(Square(2, 3), Vector3.zero, rotation, Vector3.one, Vector3.zero, work);
			var result = GeometryConform.Apply(a, b, rotation * Vector3.forward, Vector3.zero, 0, 1, false, work);
			for (int i = 0; i < a.Vertices.Length; i++)
			{
				Assert.Less((a.Vertices[i] + rotation * Vector3.forward * 3 - result.Vertices[i]).magnitude, 1e-5f);
			}
		}

		[Test]
		public void AttachmentPreservesPointIdsScaleRotationAndWindingUnderReflection()
		{
			var work = new GeometryWork();
			var source = Solid(work);
			var points = new PcgPointCloud();
			points.Add(new PointData { Position = new float3(-10, 0, 0), Normal = math.up(), Scale = 1f });
			points.Add(new PointData { Position = new float3(10, 0, 0), Normal = new float3(0, 0, 1), Angle = 90, Scale = 2f });
			points.Attributes.Set(PcgPointAttributes.Scale3, 0, new float3(1));
			points.Attributes.Set(PcgPointAttributes.Scale3, 1, new float3(-1, 2, 0.5f));
			points.Attributes.Set("link", 0, 42);
			points.Attributes.Set("link", 1, 66);
			var pivot = source.Vertices[0];
			var result = GeometryAttachment.Build(source, points, pivot, "link", "anchor", work);
			Assert.AreEqual(2 * source.Count, result.Count);
			Assert.AreEqual((Vector3)points[0].Position, result.Vertices[0]);
			Assert.AreEqual((Vector3)points[1].Position, result.Vertices[source.Vertices.Length]);
			Assert.AreEqual(18, ProfileGeometryTests.ClosedVolume(result), 1e-4);
			for (int i = 0; i < source.Vertices.Length; i++)
			{
				float3 local = source.Vertices[i] - pivot;
				Vector3 expected = points[1].Position + math.mul(points[1].Rotation, local * new float3(-2, 4, 1));
				Assert.AreEqual(expected, result.Vertices[source.Vertices.Length + i]);
				Assert.AreEqual(source.Uvs[i], result.Uvs[source.Vertices.Length + i]);
			}
			var ids = result.Attributes.GetColumn<int>("anchor").Values;
			var surfaces = result.Attributes.GetColumn<int>(GeometryMesh.Surface).Values;
			for (int i = 0; i < result.Count; i++)
			{
				Assert.AreEqual(i < source.Count ? 42 : 66, ids[i]);
				Assert.AreEqual(source.Attributes.GetColumn<int>(GeometryMesh.Surface).Values[i % source.Count], surfaces[i]);
			}
			Assert.Throws<ArgumentException>(() => GeometryAttachment.Build(source, points, pivot, "missing", "anchor", work));
			Assert.Throws<ArgumentException>(() => GeometryAttachment.Build(source, points, pivot, "", GeometryMesh.Surface, work));
		}

		[Test]
		public void InvalidEmptyOversizedAndCancelledOperationsAreBounded()
		{
			var work = new GeometryWork();
			var mesh = Square();
			Assert.AreEqual(0, GeometrySplit.Apply(null, Vector3.zero, Vector3.right, work).Negative.Count);
			Assert.AreEqual(0, GeometryConform.Apply(mesh, null, Vector3.forward, Vector3.zero, 0, 1, false, work).Count);
			Assert.AreEqual(0, GeometryAttachment.Build(mesh, new PcgPointCloud(), Vector3.zero, "", "", work).Count);
			Assert.Throws<ArgumentException>(() => GeometrySplit.Apply(mesh, Vector3.zero, Vector3.zero, work));
			Assert.Throws<ArgumentException>(() => GeometryConform.Apply(mesh, mesh, Vector3.forward, Vector3.zero, 0, 2, false, work));
			GeometryWork Cancelled() => new(new CancellationToken(true));
			Assert.Throws<OperationCanceledException>(() => GeometrySplit.Apply(mesh, Vector3.zero, Vector3.right, Cancelled()));
			Assert.Throws<OperationCanceledException>(() => GeometryConform.Apply(mesh, mesh, Vector3.forward, Vector3.zero, 0, 1, false, Cancelled()));
			var cloud = new PcgPointCloud();
			cloud.Add(new PointData { Normal = math.up(), Scale = 0 });
			Assert.Throws<ArgumentException>(() => GeometryAttachment.Build(mesh, cloud, Vector3.zero, "", "", work));
			Assert.Throws<OperationCanceledException>(() => GeometryAttachment.Build(mesh, cloud, Vector3.zero, "", "", Cancelled()));
			for (int i = 0; i < 10000; i++)
			{
				cloud.Add(new PointData { Normal = math.up(), Scale = 1 });
			}
			var detail = FaceOperations.Subdivide(mesh, 4, work);
			Assert.Throws<ArgumentException>(() => GeometryAttachment.Build(detail, cloud, Vector3.zero, "", "", work));
		}
	}
}

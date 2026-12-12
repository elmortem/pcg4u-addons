using System;
using System.Linq;
using System.Threading;
using NUnit.Framework;
using PCG.Points;
using PCG.Sweep;
using Unity.Mathematics;
using UnityEngine;

namespace PCG.Geometry.Tests
{
	public sealed class PointPathSweepTests
	{
		private static SweepProfile Profile(float width, float height)
		{
			var ring = new Vector2[] { new(-0.5f, -0.5f), new(0.5f, -0.5f), new(0.5f, 0.5f), new(-0.5f, 0.5f) };
			return SectionMath.Profile(SectionMath.Build(null, ring, true, new Vector2(width, height), 0, Vector2.zero,
				0, 0, 1, new GeometryWork()));
		}

		private static PcgPointCloud Path(params Vector3[] points)
		{
			var path = new PcgPointCloud();
			foreach (var p in points)
			{
				path.Add(new PointData { Position = p, Normal = math.up(), Scale = 1, Density = 1 });
			}
			return path;
		}

		[Test]
		public void StraightSweepHasPhysicalUVsAndSourceIndicesOnSides()
		{
			var path = Path(Vector3.zero, Vector3.forward * 2, Vector3.forward * 5);
			var source = Profile(2, 1);
			int hash = path.GetContentHash();
			var mesh = PointPathSweep.Build(source, path, Vector3.up, false, true, true, false, 0, 0, new GeometryWork());
			Assert.AreEqual(20, mesh.Count);
			Assert.AreEqual(10, ProfileGeometryTests.ClosedVolume(mesh), 1e-5);
			Assert.AreEqual(6, mesh.Uvs.Max(p => p.x));
			Assert.AreEqual(5, mesh.Uvs.Max(p => p.y));
			var segments = mesh.Attributes.GetColumn<int>("pathSegment").Values;
			var edges = mesh.Attributes.GetColumn<int>("profileEdge").Values;
			var roles = mesh.Attributes.GetColumn<int>(GeometryMesh.Surface).Values;
			Assert.AreEqual(8, segments.Count(i => i == 0));
			Assert.AreEqual(8, segments.Count(i => i == 1));
			Assert.AreEqual(4, edges.Count(i => i == -1));
			for (int i = 0; i < mesh.Count; i++)
			{
				Assert.AreEqual(roles[i] == (int)GeometrySurface.Cap, segments[i] == -1);
				Assert.AreEqual(segments[i] == -1, edges[i] == -1);
			}
			Assert.AreEqual(hash, path.GetContentHash());
		}

		[Test]
		public void MiterMaintainsWidthAcrossARightAngleWithUnequalSegments()
		{
			var path = Path(Vector3.zero, new Vector3(0, 0, 2), new Vector3(3, 0, 2));
			var mesh = PointPathSweep.Build(Profile(0.5f, 0.25f), path, Vector3.up, false, true, true,
				false, 0, 0, new GeometryWork());
			Assert.AreEqual(5 * 0.5 * 0.25, ProfileGeometryTests.ClosedVolume(mesh), 1e-5);
			Assert.IsTrue(mesh.Vertices.Any(v => (v - new Vector3(0.25f, 0.125f, 1.75f)).magnitude < 1e-5f));
			Assert.IsTrue(mesh.Vertices.Any(v => (v - new Vector3(-0.25f, 0.125f, 2.25f)).magnitude < 1e-5f));
		}

		[Test]
		public void PointScaleChangesWidthAndHeightWhileAnOpenProfileStaysASheet()
		{
			var path = Path(Vector3.zero, Vector3.forward * 3);
			path.Attributes.Set(PcgPointAttributes.Scale3, 0, new float3(1));
			path.Attributes.Set(PcgPointAttributes.Scale3, 1, new float3(1, 0.5f, 4));
			var last = path[1];
			last.Scale = 2;
			path[1] = last;
			var mesh = PointPathSweep.Build(Profile(2, 1), path, Vector3.up, false, true, true,
				true, 0, 0, new GeometryWork());
			Assert.AreEqual(9, ProfileGeometryTests.ClosedVolume(mesh), 1e-5);
			var ribbon = SweepProfileBuilder.Build(ProfileShape.Ribbon, 2, 1, 0, null, false, null);
			var strip = PointPathSweep.Build(ribbon, path, Vector3.up, false, true, true, false, 0, 0, new GeometryWork());
			Assert.AreEqual(2, strip.Count);
			var a = strip.Vertices[strip.Triangles[0]];
			var b = strip.Vertices[strip.Triangles[1]];
			var c = strip.Vertices[strip.Triangles[2]];
			Assert.Greater(Vector3.Cross(b - a, c - a).y, 0);
		}

		[Test]
		public void ClosedPathHasOneContinuousSeamAndNoCapsEvenWithSpatialTwist()
		{
			var points = Path(Vector3.zero, new Vector3(0, 0, 4), new Vector3(4, 0, 4), new Vector3(4, 0, 0));
			var profile = Profile(0.25f, 0.25f);
			var mesh = PointPathSweep.Build(profile, points, Vector3.up, true, true, true, false, 0, 0, new GeometryWork());
			Assert.AreEqual(1, ProfileGeometryTests.ClosedVolume(mesh), 1e-4);
			Assert.AreEqual(32, mesh.Count);
			Assert.AreEqual(16, mesh.Uvs.Max(p => p.y));
			Assert.IsTrue(mesh.Attributes.GetColumn<int>("pathSegment").Values.All(i => i >= 0));
			points = Path(Vector3.zero, new Vector3(0, 0, 4), new Vector3(3, 1, 5),
				new Vector3(5, 0, 2), new Vector3(4, -1, 0));
			GeometryMesh Run()
			{
				return PointPathSweep.Build(profile, points, Vector3.up, true, true, false, false, 20, 360, new GeometryWork());
			}
			var twisted = Run();
			Assert.Greater(ProfileGeometryTests.ClosedVolume(twisted), 0);
			Assert.AreEqual(twisted.GetContentHash(), Run().GetContentHash());
		}

		[Test]
		public void InvalidTurnsSelfCrossingsFoldsAndCancellationAreRejected()
		{
			var line = Path(Vector3.zero, Vector3.forward);
			var work = new GeometryWork();
			GeometryMesh Run(PcgPointCloud path, float twist = 0, bool closed = false)
			{
				return PointPathSweep.Build(Profile(3, 1), path, Vector3.up, closed, true, true, false, 0, twist, work);
			}
			Assert.AreEqual(0, Run(null).Count);
			Assert.Throws<ArgumentException>(() => Run(Path(Vector3.zero)));
			Assert.Throws<ArgumentException>(() => Run(Path(Vector3.zero, Vector3.zero)));
			Assert.Throws<ArgumentException>(() => Run(Path(Vector3.zero, Vector3.up)));
			Assert.Throws<ArgumentException>(() => Run(Path(Vector3.zero, Vector3.forward, Vector3.zero)));
			Assert.Throws<ArgumentException>(() => Run(Path(Vector3.zero, Vector3.forward, Vector3.right + Vector3.forward)));
			Assert.Throws<ArgumentException>(() => Run(Path(Vector3.zero, new Vector3(8, 0, 8), new Vector3(0, 0, 8), Vector3.right * 8)));
			Assert.Throws<ArgumentException>(() => Run(line, 180));
			Assert.Throws<ArgumentException>(() => Run(Path(Vector3.zero, Vector3.forward * 8, Vector3.right * 8), 45, true));
			Assert.Throws<OperationCanceledException>(() => PointPathSweep.Build(Profile(1, 1), line, Vector3.up, false,
				true, true, false, 0, 0, new GeometryWork(new CancellationToken(true))));
		}
	}
}

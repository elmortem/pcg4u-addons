using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using NUnit.Framework;
using PCG.Sweep;
using UnityEngine;

namespace PCG.Geometry.Tests
{
	public sealed class ProfileGeometryTests
	{
		private static readonly Vector2[] Square =
		{
			new(-1, -1), new(1, -1), new(1, 1), new(-1, 1)
		};

		private static GeometrySection Section(Vector2[] points, float station = 0, bool closed = true)
		{
			return SectionMath.Build(null, points, closed, Vector2.one, 0, Vector2.zero, station, 0, 1, new GeometryWork());
		}

		[Test]
		public void SweepRectangleRetainsCornersAndFlatCaps()
		{
			var profile = SweepProfileBuilder.Build(ProfileShape.Rectangle, 4, 3, 0, null, true, null);
			var mesh = ProfileSolids.Extrude(profile, 2, 0, 0, 1, true, new GeometryWork());
			Assert.AreEqual(12, mesh.Count);
			Assert.AreEqual(24, ClosedVolume(mesh), 1e-5);
			Assert.AreEqual(8, profile.Points.Length);
		}

		[Test]
		public void ConcaveOutlineHasExactCapsInEitherDirection()
		{
			var points = new Vector2[] { new(0, 0), new(2, 0), new(2, 1), new(1, 1), new(1, 2), new(0, 2) };
			for (int i = 0; i < 2; i++)
			{
				var profile = SectionMath.Profile(Section(points));
				Assert.AreEqual(6, ClosedVolume(ProfileSolids.Extrude(profile, 2, 0, 0, 1, true, new GeometryWork())), 1e-5);
				Array.Reverse(points);
			}
		}

		[Test]
		public void HollowSectionIsOpenThroughItsCenterWithOrWithoutBevels()
		{
			var profile = SectionMath.Profile(Section(Square));
			var plain = ProfileSolids.Extrude(profile, 2, 0.25f, 0, 1, true, new GeometryWork());
			Assert.AreEqual(3.5, ClosedVolume(plain), 1e-5);
			var rounded = ProfileSolids.Extrude(profile, 2, 0.25f, 0.08f, 4, true, new GeometryWork());
			double volume = ClosedVolume(rounded);
			Assert.That(volume, Is.GreaterThan(3.0).And.LessThan(3.5));
			var ids = rounded.Attributes.GetColumn<int>(GeometryMesh.Surface).Values;
			CollectionAssert.Contains(ids, (int)GeometrySurface.Bevel);
			CollectionAssert.Contains(ids, (int)GeometrySurface.Interior);
			foreach (var p in rounded.Vertices)
			{
				Assert.GreaterOrEqual(Math.Max(Math.Abs(p.x), Math.Abs(p.y)), 0.75f);
			}
		}

		[Test]
		public void RoundedCornersRetainStationAndProduceAnInteroperableProfile()
		{
			var work = new GeometryWork();
			var section = SectionMath.Build(null, Square, true, new Vector2(-2, 1), 90, Vector2.up, 4, 0.1f, 3, work);
			var profile = SectionMath.Profile(section);
			Assert.AreEqual(4f, section.Station);
			Assert.AreEqual(16, section.Count);
			Assert.AreEqual(section.Count, section.Attributes.Count);
			Assert.IsTrue(profile.Closed);
			CollectionAssert.AreEqual(section.Points, SectionMath.Read(profile, work));
			Assert.Greater(ClosedVolume(ProfileSolids.Extrude(profile, 1, 0, 0, 1, true, work)), 7.8);
		}

		[Test]
		public void ProfileTransferRejectsLostCornersAndInvalidSegments()
		{
			var work = new GeometryWork();
			var profile = SweepProfileBuilder.Build(ProfileShape.Pipe, 2, 120, 24, null, true, null);
			Assert.AreEqual(24, SectionMath.Read(profile, work).Length);
			profile.Segments[profile.Segments.Length - 1] = 1;
			Assert.Throws<ArgumentException>(() => SectionMath.Read(profile, work));
			profile.Segments[0] = profile.Points.Length;
			Assert.Throws<ArgumentException>(() => SectionMath.Read(profile, work));
			profile.Segments = new[] { 0, 1, 2 };
			Assert.Throws<ArgumentException>(() => SectionMath.Read(profile, work));
			var shortEdge = Section(new Vector2[] { new(0, 0), new(0.00005f, 0), new(1, 1) }, 0, false);
			Assert.Throws<ArgumentException>(() => SectionMath.Profile(shortEdge));
		}

		[Test]
		public void LoftMatchesDifferentEdgeCountsAndSortsByStation()
		{
			var a = Section(Square, -2);
			var b = Section(new Vector2[] { new(-1, -1), new(1, -1), new(0, 1) }, 1);
			var c = Section(Square, 2);
			var mesh = SectionLoft.Build(new[] { c, b, a }, true, new GeometryWork());
			var ordered = SectionLoft.Build(new[] { a, b, c }, true, new GeometryWork());
			Assert.That(ClosedVolume(mesh), Is.GreaterThan(0));
			Assert.AreEqual(ordered.GetContentHash(), mesh.GetContentHash());
			Assert.AreEqual(4, a.Count);
			Assert.AreEqual(3, b.Count);
		}

		[Test]
		public void LatheClosesAtPolesAndKeepsTheSeamInPlace()
		{
			const int sides = 16;
			var line = Section(new Vector2[] { new(1, 1), new(1, -1) }, 0, false);
			var mesh = ProfileSolids.Revolve(SectionMath.Profile(line), 0, sides, true, new GeometryWork());
			Assert.AreEqual(sides * 4, mesh.Count);
			Assert.AreEqual(sides * Math.Sin(2 * Math.PI / sides), ClosedVolume(mesh), 1e-5);
			var closed = ProfileSolids.Revolve(SectionMath.Profile(Section(Square)), 3, sides, true, new GeometryWork());
			Assert.AreEqual(sides * 8, closed.Count);
			Assert.AreEqual(12 * sides * Math.Sin(2 * Math.PI / sides), ClosedVolume(closed), 1e-4);
		}

		[Test]
		public void MirrorAndMergePreserveOrientationAttributesAndInputs()
		{
			var work = new GeometryWork();
			var mesh = ProfileSolids.Extrude(SectionMath.Profile(Section(Square)), 1, 0, 0, 1, true, work);
			mesh.Attributes.Set("groupId", 0, 26);
			int hash = mesh.GetContentHash();
			var reflected = GeometryOperations.Transform(mesh, Vector3.right * 5f, Quaternion.identity, new Vector3(-1, 2, 1), Vector3.zero, work);
			var merged = GeometryOperations.Merge(new[] { mesh, reflected }, work);
			Assert.AreEqual(hash, mesh.GetContentHash());
			Assert.AreEqual(26, merged.Attributes.GetColumn<int>("groupId").Values[mesh.Count]);
			Assert.AreEqual(12, ClosedVolume(merged), 1e-5);
			CollectionAssert.AreEqual(mesh.Uvs, reflected.Uvs);
		}

		[Test]
		public void RejectsInvalidOutlinesDimensionsAndExcessiveResolution()
		{
			var work = new GeometryWork();
			Assert.Throws<ArgumentException>(() => Section(new Vector2[] { new(0, 0), new(1, 1), new(1, 0), new(0, 1) }));
			var profile = SectionMath.Profile(Section(Square));
			Assert.Throws<ArgumentException>(() => ProfileSolids.Extrude(profile, 1, 1.1f, 0, 1, true, work));
			Assert.Throws<ArgumentException>(() => ProfileSolids.Extrude(profile, 1, 0.2f, 0.15f, 1, true, work));
			Assert.Throws<ArgumentException>(() => ProfileSolids.Revolve(profile, 0, 24, true, work));
			Assert.Throws<ArgumentException>(() => ProfileSolids.Revolve(profile, 3, int.MaxValue, true, work));
			Assert.Throws<ArgumentException>(() => SectionLoft.Build(new[] { Section(Square), Section(Square) }, true, work));
			Assert.AreEqual(0, GeometryOperations.Merge(Array.Empty<GeometryMesh>(), work).Count);
			Assert.AreEqual(0, ProfileSolids.Extrude(null, 1, 0, 0, 1, true, work).Count);
			Assert.Throws<OperationCanceledException>(() =>
				ProfileSolids.Extrude(profile, 1, 0, 0, 1, true, new GeometryWork(new CancellationToken(true))));
		}

		[Test]
		public void CacheRoundTripPreservesEveryChannelAndDetectsTruncation()
		{
			var section = Section(Square);
			var profile = SectionMath.Profile(section);
			var mesh = ProfileSolids.Revolve(profile, 3f, 384, true, new GeometryWork());
			Assert.AreEqual(section.GetContentHash(), RoundTrip(section).GetContentHash());
			Assert.AreEqual(profile.GetContentHash(), RoundTrip(profile).GetContentHash());
			Assert.AreEqual(mesh.GetContentHash(), RoundTrip(mesh).GetContentHash());
		}

		private static T RoundTrip<T>(T value)
		{
			var codec = new GeometrySerializer();
			Assert.IsTrue(codec.CanHandle(typeof(T)));
			using var stream = new MemoryStream();
			using var writer = new BinaryWriter(stream);
			codec.Write(writer, value);
			writer.Flush();
			stream.Position = 0;
			using var reader = new BinaryReader(stream);
			var copy = (T)codec.Read(reader, typeof(T));
			Assert.AreEqual(stream.Length, stream.Position);
			stream.SetLength(stream.Length / 2);
			stream.Position = 0;
			Assert.Throws<EndOfStreamException>(() => codec.Read(reader, typeof(T)));
			return copy;
		}

		internal static double ClosedVolume(GeometryMesh mesh)
		{
			Assert.AreEqual(mesh.Count, mesh.Attributes.Count);
			Assert.AreEqual(mesh.Vertices.Length, mesh.Uvs.Length);
			var edges = new Dictionary<(Vector3, Vector3), int>();
			double volume = 0;
			for (int i = 0; i < mesh.Triangles.Length; i += 3)
			{
				var a = mesh.Vertices[mesh.Triangles[i]];
				var b = mesh.Vertices[mesh.Triangles[i + 1]];
				var c = mesh.Vertices[mesh.Triangles[i + 2]];
				var normal = Vector3.Cross(b - a, c - a);
				Assert.Greater(normal.sqrMagnitude, 0);
				volume += Vector3.Dot(a, normal) / 6.0;
				Edge(a, b);
				Edge(b, c);
				Edge(c, a);
			}
			foreach (var pair in edges)
			{
				var (a, b) = pair.Key;
				Assert.AreEqual(1, pair.Value);
				Assert.IsTrue(edges.ContainsKey((b, a)), $"Missing reverse edge {a} to {b}.");
			}
			return volume;

			void Edge(Vector3 a, Vector3 b)
			{
				edges.TryGetValue((a, b), out int count);
				edges[(a, b)] = count + 1;
			}
		}
	}
}

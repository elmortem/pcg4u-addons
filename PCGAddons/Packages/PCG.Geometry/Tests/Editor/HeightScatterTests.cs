using System;
using System.Threading;
using NUnit.Framework;
using PCG.Points;
using UnityEngine;

namespace PCG.Geometry.Tests
{
	public sealed class HeightScatterTests
	{
		private static GeometryMesh Patch()
		{
			var layer = new HeightBand
			{
				Size = new Vector2(16, 18),
				Height = 2f,
				Slope = new Vector2(.5f, 0),
				Surface = 12
			};
			return HeightPatch.Build(Vector3.zero, new Vector2(8, 8), 16, 19, new[] { layer }, new GeometryWork());
		}

		[Test]
		public void SlopeAndFaceMaterialControlScatter()
		{
			var land = Patch();
			Assert.AreEqual(289, land.Vertices.Length);
			Assert.AreEqual(512, land.Count);
			var first = new SurfaceScatterRule
			{
				Id = 17, Center = new Vector3(2, .4f, 0), ScaleRange = new Vector2(3, 3),
				YawRange = new Vector2(25, 25), MinUp = .8f, Surface = 12, Attempts = 1
			};
			var wrongSlot = first;
			wrongSlot.Surface = 2;
			var tooSteep = first;
			tooSteep.MinUp = .99f;
			var tooHigh = first;
			tooHigh.HeightRange = new Vector2(-10, 2.9f);
			var output = new PcgPointCloud();
			SurfaceScatter.Build(land, 1, new[] { first, wrongSlot, tooSteep, tooHigh }, output, new GeometryWork());
			Assert.AreEqual(1, output.Count);
			Assert.AreEqual(3.4f, output[0].Position.y, .0001f);
			Assert.AreEqual(3, output[0].Scale);
			Assert.AreEqual(17, output.Attributes.Get<int>("model", 0));
			Assert.AreEqual(25f, output.Attributes.Get<float>("yaw", 0));
		}

		[Test]
		public void SeedAndSpacingApplyAcrossRules()
		{
			var rule = new SurfaceScatterRule { Id = 2, Absolute = true, Attempts = 70, Size = new Vector2(4, 4), Spacing = .3f };
			var second = rule;
			second.Id = 4;
			var a = new PcgPointCloud();
			var b = new PcgPointCloud();
			foreach (var output in new[] { a, b })
			{
				SurfaceScatter.Build(null, 345, new[] { rule, second }, output, new GeometryWork());
			}
			Assert.Greater(a.Count, 5);
			Assert.AreEqual(a.Count, b.Count);
			for (int i = 0; i < a.Count; i++)
			{
				Assert.AreEqual(a[i].Position, b[i].Position);
				for (int j = 0; j < i; j++)
				{
					Assert.GreaterOrEqual(Vector3.Distance(a[i].Position, a[j].Position), .6f);
				}
			}
		}

		[Test]
		public void RejectsInvalidInputAndCanceledWork()
		{
			var work = new GeometryWork(new CancellationToken(true));
			Assert.Throws<OperationCanceledException>(() => SurfaceScatter.Build(null, 1, Array.Empty<SurfaceScatterRule>(), new PcgPointCloud(), work));
			Assert.Throws<OperationCanceledException>(() => HeightPatch.Build(Vector3.zero, Vector2.one, 5, 1, Array.Empty<HeightBand>(), work));
			Assert.Throws<ArgumentException>(() => HeightPatch.Build(Vector3.zero, Vector2.one, 1001, 1, Array.Empty<HeightBand>(), new GeometryWork()));
			Assert.Throws<ArgumentException>(() => SurfaceScatter.Build(null, 1, new[] { new SurfaceScatterRule { Spacing = -1 } }, new PcgPointCloud(), new GeometryWork()));
		}
	}
}
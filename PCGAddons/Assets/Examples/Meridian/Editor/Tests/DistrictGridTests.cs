using System;
using System.Linq;
using System.Threading;
using NUnit.Framework;
using PCG.Points;
using PCG.Splines;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Splines;

namespace PCG.Geometry.Examples.Tests
{
	public sealed class DistrictGridTests
	{
		private static Vector2[] Square(int n)
		{
			float r = 10 * n + 6;
			var knots = new[] { new float3(-r, 0, -r), new float3(r, 0, -r), new float3(r, 0, r), new float3(-r, 0, r) };
			var input = new PcgSplineSet();
			input.Add(new Spline(knots, TangentMode.Linear, true));
			return DistrictGrid.Sample(input);
		}

		private static DistrictRule Rule(DistrictZone zone)
		{
			return new DistrictRule { Zone = zone, Probability = 1, Models = new[] { (int)zone } };
		}

		private static PcgPointCloud Generate(Vector2[] outline, params DistrictRule[] rules)
		{
			var cloud = new PcgPointCloud();
			DistrictGrid.Build(outline, 712, Vector2.zero, 10, 1, Vector2.zero, 100, rules, cloud, CancellationToken.None);
			return cloud;
		}

		[Test]
		public void ResizingPreservesUnchangedBlockChoices()
		{
			var rule = Rule(DistrictZone.Block);
			rule.Models = new[] { 7, 8, 9 };
			rule.QuarterTurn = true;
			rule.HeightRange = new Vector2(.8f, 1.3f);
			var a = Generate(Square(2), rule);
			var b = Generate(Square(4), rule);
			Assert.AreEqual(25, a.Count);
			Assert.AreEqual(81, b.Count);
			for (int i = 0; i < a.Count; i++)
			{
				int j = Enumerable.Range(0, b.Count).Single(j => b[j].Position.Equals(a[i].Position));
				Assert.AreEqual(a[i].Angle, b[j].Angle);
				Assert.AreEqual(a.Attributes.Get<int>("model", i), b.Attributes.Get<int>("model", j));
				Assert.AreEqual(a.Attributes.Get<float>("heightScale", i), b.Attributes.Get<float>("heightScale", j));
			}
		}

		[Test]
		public void JunctionNeedsSpaceForAllApproaches()
		{
			var rules = new[] { Rule(DistrictZone.Hub), Rule(DistrictZone.ExitX), Rule(DistrictZone.ExitZ) };
			Assert.AreEqual(0, Generate(Square(1), rules).Count);
			var sites = Generate(Square(3), rules);
			Assert.AreEqual(5, sites.Count);
			for (int i = 1; i < sites.Count; i++)
			{
				var p = sites[i].Position;
				Assert.AreEqual(30, math.length(p), .001f);
				Assert.AreEqual(p.x + p.z < 0 ? 180 : 0, sites[i].Angle);
			}
			Assert.AreEqual(9, Generate(Square(1), Rule(DistrictZone.Parcel)).Count);
			Assert.AreEqual(17, Generate(Square(3), Rule(DistrictZone.NorthSouth), Rule(DistrictZone.EastWest),
				Rule(DistrictZone.ExitX), Rule(DistrictZone.ExitZ), Rule(DistrictZone.Reserve)).Count);
		}

		[Test]
		public void ReentrantBoundaryRejectsBlockEvenWhenCornersFit()
		{
			var outline = new Vector2[] { new(-7,-7), new(7,-7), new(7,7), new(4,7), new(4,1), new(3,1), new(3,7), new(-7,7) };
			Assert.AreEqual(0, Generate(outline, Rule(DistrictZone.Block)).Count);
			Array.Reverse(outline);
			Assert.AreEqual(0, Generate(outline, Rule(DistrictZone.Block)).Count);
		}

		[Test]
		public void ExitApronsReplaceOnlyTheFourTerminalRoadTiles()
		{
			var tile = Rule(DistrictZone.Block);
			tile.SkipAtExit = true;
			Assert.AreEqual(49 - 4, Generate(Square(3), tile).Count);
			Assert.AreEqual(9, Generate(Square(1), tile).Count);
		}

		[Test]
		public void PairedRowsRotateWithTheirLane()
		{
			var rule = Rule(DistrictZone.Block);
			rule.Offset = new Vector3(3, 2, 0);
			rule.Step = Vector3.forward;
			rule.Repeats = 3;
			rule.Copies = 2;
			rule.Slope = 4;
			var points = Generate(Square(0), rule);
			Assert.AreEqual(6, points.Count);
			Assert.AreEqual(-2f, points[5].Position.z, .001f);
			Assert.AreEqual(4, points.Attributes.Get<float>("pitchDegrees", 5));
		}

		[Test]
		public void OpenBoundaryAndExcessiveGridsStopWithAnError()
		{
			var input = new PcgSplineSet();
			input.Add(new Spline());
			Assert.Throws<ArgumentException>(() => DistrictGrid.Sample(input));
			Assert.Throws<ArgumentException>(() => Generate(Square(100), Rule(DistrictZone.Block)));
			Assert.Throws<OperationCanceledException>(() => DistrictGrid.Build(Square(1), 1, Vector2.zero, 10, 0,
				Vector2.zero, 1, Array.Empty<DistrictRule>(), new PcgPointCloud(), new CancellationToken(true)));
		}
	}
}

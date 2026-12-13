using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using NUnit.Framework;
using PCG.Points;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Splines;

namespace PCG.Geometry.Examples.Tests
{
	public sealed class StreetNetworkTests
	{
		private static readonly StreetLine District = new(new float2[]
		{
			new(-128, -128), new(128, -128), new(128, 128), new(-128, 128)
		}, true);
		private static readonly StreetLine[] Cross =
		{
			new(new float2[] { new(-160, 0), new(160, 0) }, false),
			new(new float2[] { new(0, -160), new(0, 160) }, false)
		};

		private static StreetNetworkNode Settings()
		{
			return new StreetNetworkNode
			{
				Seed = 120,
				Buildings = new List<int> { 5, 6 },
				Cars = new List<int> { 3, 4 },
				TileModel = 1,
				GroundModel = 0,
				TreeModel = 7,
				WalkerModel = 8,
				StreetModel = 9
			};
		}

		[Test]
		public void ReducingNearlyStraightSegmentsKeepsTheExactEndsAndReversals()
		{
			var axis = new StreetLine(new float2[]
			{
				new(-20.0123f, 0), new(-10, .01f), new(0, -.015f), new(10, .002f), new(27.8934f, 0)
			}, false);
			var shortAxis = axis.Simplify();
			Assert.IsFalse(shortAxis.Closed);
			Assert.AreEqual(2, shortAxis.Vertices.Length);
			Assert.AreEqual(axis.Vertices[0], shortAxis.Vertices[0]);
			Assert.AreEqual(axis.Vertices[^1], shortAxis.Vertices[^1]);
			var reverse = new StreetLine(new float2[]
			{
				new(0, 0), new(10, 0), new(30, 0), new(20, 0), new(15, 0)
			}, false);
			CollectionAssert.Contains(reverse.Simplify().Vertices, new float2(30, 0));
		}

		[Test]
		public void ClosedStreetKeepsItsSeamAndSeparateTrafficDirections()
		{
			var axis = new StreetLine(new float2[]
			{
				new(-50, -50), new(0, -50), new(50, -50), new(50, 0), new(50, 50),
				new(0, 50), new(-50, 50), new(-50, 0)
			}, true);
			var reduced = axis.Simplify();
			Assert.IsTrue(reduced.Closed);
			Assert.AreEqual(4, reduced.Vertices.Length);
			Assert.AreEqual(axis.Vertices[0], reduced.Vertices[0]);
			Assert.AreNotEqual(reduced.Vertices[0], reduced.Vertices[^1]);
			var settings = Settings();
			settings.WalkerModel = -1;
			var plan = StreetPlan.Build(settings, District, new[] { axis }, null, 0, new PcgPointCloud(), CancellationToken.None);
			Assert.AreEqual(2, plan.Routes.Count);
			Assert.IsTrue(plan.Routes.All(r => r.Closed));
			Assert.IsTrue(plan.Lots.Regions.Any(r => r.Contains(new float2(5, 5))));
		}

		[Test]
		public void CrossingCreatesNavigableRoadsAndSixteenLots()
		{
			var points = new PcgPointCloud();
			var plan = StreetPlan.Build(Settings(), District, Cross, null, 0, points, CancellationToken.None);
			Assert.AreEqual(16, plan.Lots.Count);
			Assert.AreEqual(6, plan.Routes.Count);
			Assert.AreEqual(16, Enumerable.Range(0, points.Count).Count(i => points.Attributes.Get<int>("model", i) is 5 or 6));
			Assert.IsTrue(plan.Routes.All(r => r.Closed));
			Assert.IsTrue(plan.Geometry.Count > 10);
			Assert.AreEqual(plan.Geometry.Count, plan.Geometry.Attributes.Count);
			var materials = plan.Geometry.Attributes.GetColumn<int>(GeometryMesh.Surface);
			var slots = new HashSet<int>();
			for (int i = 0; i < plan.Geometry.Count; i++)
			{
				slots.Add(materials.Values[i]);
				var a = plan.Geometry.Vertices[plan.Geometry.Triangles[3 * i]];
				var b = plan.Geometry.Vertices[plan.Geometry.Triangles[3 * i + 1]];
				var c = plan.Geometry.Vertices[plan.Geometry.Triangles[3 * i + 2]];
				Assert.Greater(Vector3.Cross(b - a, c - a).sqrMagnitude, 0);
			}
			CollectionAssert.IsSubsetOf(new[] { 0, 6, 7, 8, 9 }, slots);
		}

		[Test]
		public void OpenStreetHasSmoothTurnaroundsInsideTheDistrict()
		{
			var settings = Settings();
			settings.WalkerModel = -1;
			var points = new PcgPointCloud();
			var plan = StreetPlan.Build(settings, District, new[] { Cross[0] }, null, 0, points, CancellationToken.None);
			var route = plan.Routes.Single();
			Assert.IsTrue(route.Closed);
			var knots = route.Knots;
			for (int i = 0; i < knots.Length; i++)
			{
				var current = knots[i];
				var incoming = current - knots[(i + knots.Length - 1) % knots.Length];
				var outgoing = knots[(i + 1) % knots.Length] - current;
				Assert.Greater(math.dot(math.normalizesafe(incoming), math.normalizesafe(outgoing)), .98f);
				Assert.Less(math.abs(current.x), 127);
				Assert.LessOrEqual(math.abs(current.z), settings.Width * .25f + .001f);
			}
			var spline = new Spline(knots, TangentMode.Linear, true);
			int cars = 0;
			for (int i = 0; i < points.Count; i++)
			{
				if (points.Attributes.Get<int>("route", i) == 0)
				{
					cars++;
					float t = points.Attributes.Get<float>("distance", i) / spline.GetLength();
					Assert.Less(math.distance(spline.EvaluatePosition(t), points[i].Position), .02f);
				}
			}
			Assert.Greater(cars, 10);
		}

		[Test]
		public void ClippedLoopJoinsTheTwoPiecesAtItsOriginalSeam()
		{
			var settings = Settings();
			settings.WalkerModel = -1;
			var loop = new StreetLine(new float2[]
			{
				new(-60, 0), new(-60, -70), new(170, -70), new(170, 70), new(-60, 70)
			}, true);
			var plan = StreetPlan.Build(settings, District, new[] { loop }, null, 0, new PcgPointCloud(), CancellationToken.None);
			var route = plan.Routes.Single();
			Assert.IsTrue(route.Closed);
			Assert.IsTrue(route.Knots.All(p => p.x < 127));
		}

		[Test]
		public void CurvedStreetsKeepBuildingCornersInsideTheirLots()
		{
			var curve = new Spline(new float3[] { new(-153, 0, -39), new(-43, 0, 25), new(63, 0, -10), new(146, 0, 101) });
			var streets = new[] { StreetLine.Sample(curve, 3), Cross[1] };
			var points = new PcgPointCloud();
			var plan = StreetPlan.Build(Settings(), District, streets, null, 0, points, CancellationToken.None);
			int count = 0;
			for (int i = 0; i < points.Count; i++)
			{
				if (points.Attributes.Get<int>("model", i) is not (5 or 6))
				{
					continue;
				}
				count++;
				var p = points[i];
				var region = plan.Lots.Regions.Single(r => r.Contains(p.Position.xz));
				var rotation = Quaternion.Euler(0, p.Angle, 0);
				foreach (var x in new[] { -36, 36 })
				{
					foreach (var z in new[] { -36, 36 })
					{
						var v = rotation * new Vector3(x, 0, z) * p.Scale;
						Assert.IsTrue(region.Contains(p.Position.xz + new float2(v.x, v.z)));
					}
				}
			}
			Assert.Greater(count, 4);
		}

		[Test]
		public void ClosedRoadPreservesInteriorAndStableTraffic()
		{
			var loop = new StreetLine(new float2[]
			{
				new(-69, -62), new(68, -62), new(68, 61), new(-69, 61)
			}, true);
			var a = new PcgPointCloud();
			var b = new PcgPointCloud();
			var plan = StreetPlan.Build(Settings(), District, new[] { loop }, null, 0, a, CancellationToken.None);
			StreetPlan.Build(Settings(), District, new[] { loop }, null, 0, b, CancellationToken.None);
			Assert.AreEqual(a.Count, b.Count);
			Assert.IsTrue(plan.Routes.All(r => r.Closed));
			Assert.IsTrue(plan.Lots.Regions.Any(r => r.Contains(new float2(10, 10))));
			for (int i = 0; i < a.Count; i++)
			{
				Assert.AreEqual(a[i].Position, b[i].Position);
				Assert.AreEqual(a.Attributes.Get<int>("model", i), b.Attributes.Get<int>("model", i));
				int route = a.Attributes.Get<int>("route", i);
				if (route < 0)
				{
					continue;
				}
				var path = plan.Routes[route];
				var spline = new Spline(path.Knots, TangentMode.Linear, path.Closed);
				float t = a.Attributes.Get<float>("distance", i) / spline.GetLength();
				Assert.Less(math.distance(spline.EvaluatePosition(t), a[i].Position), .02f);
			}
		}

		[Test]
		public void ReplacesOnlySelectedTilesAndKeepsUpstreamRoutes()
		{
			var input = new PcgPointCloud();
			void Point(float x, int model, int route)
			{
				int row = input.Count;
				input.Add(new PointData { Position = new float3(x, 0, 0), Scale = 1 });
				input.Attributes.Set("model", row, model);
				input.Attributes.Set("route", row, route);
				input.Attributes.Set("distance", row, 12f);
			}
			Point(0, 0, -1);
			Point(0, 1, -1);
			Point(8, 22, -1);
			Point(192, 1, -1);
			Point(186, 3, 2);
			var points = new PcgPointCloud();
			StreetPlan.Build(Settings(), District, Cross, input, 4, points, CancellationToken.None);
			Assert.AreEqual(0, points.Attributes.Get<int>("model", 0));
			Assert.AreEqual(192, points[1].Position.x);
			Assert.AreEqual(2, points.Attributes.Get<int>("route", 2));
			Assert.AreEqual(12, points.Attributes.Get<float>("distance", 2));
			Assert.GreaterOrEqual(points.Attributes.Get<int>("route", 3), 4);
			Assert.AreEqual(5, input.Count);
			Assert.IsFalse(Enumerable.Range(0, points.Count).Any(i => points.Attributes.Get<int>("model", i) == 22));
		}

		[Test]
		public void GroundOriginMovesTheWholeNetworkWithoutMovingUpstreamRowsTwice()
		{
			var settings = Settings();
			settings.GroundModel = 77;
			var shift = new float3(93.25f, 0, -41.5f);
			var a = new PcgPointCloud();
			var b = new PcgPointCloud();
			var source = Generate(float3.zero, a);
			var moved = Generate(shift, b);
			Assert.AreEqual(source.Lots.Count, moved.Lots.Count);
			Assert.Greater(source.Lots.Count, 0);
			Assert.AreEqual(source.Routes.Count, moved.Routes.Count);
			Assert.Greater(source.Routes.Count, 0);
			Assert.AreEqual(source.Geometry.Count, moved.Geometry.Count);
			Assert.Greater(source.Geometry.Count, 0);
			Assert.AreEqual(a.Count, b.Count);
			Assert.AreEqual(shift, b[0].Position);
			Assert.AreEqual(1f, b.Attributes.Get<float>("heightScale", 0));
			Assert.AreEqual(float3.zero, b[b.Count - 1].Position);
			for (int i = 0; i < a.Count - 1; i++)
			{
				Assert.AreEqual(a[i].Position + shift, b[i].Position);
				Assert.AreEqual(a.Attributes.Get<int>("model", i), b.Attributes.Get<int>("model", i));
			}
			for (int i = 0; i < source.Geometry.Vertices.Length; i++)
			{
				Assert.AreEqual(source.Geometry.Vertices[i] + (Vector3)shift, moved.Geometry.Vertices[i]);
			}
			for (int i = 0; i < source.Lots.Count; i++)
			{
				Assert.AreEqual(source.Lots.Regions[i].Outer[0] + shift.xz, moved.Lots.Regions[i].Outer[0]);
			}
			for (int i = 0; i < source.Routes.Count; i++)
			{
				Assert.AreEqual(source.Routes[i].Knots[0] + shift, moved.Routes[i].Knots[0]);
			}

			StreetPlan Generate(float3 origin, PcgPointCloud cloud)
			{
				var input = new PcgPointCloud();
				input.Add(new PointData { Position = origin });
				input.Attributes.Set("model", 0, settings.GroundModel);
				input.Add(new PointData { Position = origin });
				input.Attributes.Set("model", 1, settings.TileModel);
				return StreetPlan.Build(settings, District, Cross, input, 0, cloud, CancellationToken.None);
			}
		}

		[Test]
		public void TrafficKeepsItsClearanceAcrossAWholePeriod()
		{
			var settings = Settings();
			settings.Width = 12;
			var points = new PcgPointCloud();
			var plan = StreetPlan.Build(settings, District, Cross, null, 0, points, CancellationToken.None);
			CheckTraffic(plan, points, 2);
		}

		private static void CheckTraffic(StreetPlan plan, PcgPointCloud points, int lanes)
		{
			var active = new List<(int Lane, float Start)>();
			var counts = new int[lanes];
			var cumulative = new float[lanes][];
			float period = 0;
			for (int lane = 0; lane < lanes; lane++)
			{
				var knots = plan.Routes[lane].Knots;
				cumulative[lane] = new float[knots.Length + 1];
				for (int i = 0; i < knots.Length; i++)
				{
					cumulative[lane][i + 1] = cumulative[lane][i] + math.distance(knots[i], knots[(i + 1) % knots.Length]);
				}
			}
			for (int i = 0; i < points.Count; i++)
			{
				float cycle = points.Attributes.Get<float>("routePeriod", i);
				if (points.Attributes.Get<int>("model", i) is not (3 or 4))
				{
					Assert.AreEqual(0, cycle);
					continue;
				}
				int lane = points.Attributes.Get<int>("route", i);
				Assert.Greater(cycle, 0);
				if (period == 0)
				{
					period = cycle;
				}
				Assert.AreEqual(period, cycle);
				counts[lane]++;
				active.Add((lane, points.Attributes.Get<float>("distance", i)));
			}
			Assert.IsTrue(counts.All(n => n >= 2));
			var positions = new float3[active.Count];
			float closest = float.MaxValue;
			for (int sample = 0; sample <= 512; sample++)
			{
				for (int i = 0; i < active.Count; i++)
				{
					var (lane, start) = active[i];
					var knots = plan.Routes[lane].Knots;
					var lengths = cumulative[lane];
					float d = Mathf.Repeat(start + sample * lengths[^1] / 512f, lengths[^1]);
					int k = Array.BinarySearch(lengths, d);
					if (k < 0)
					{
						k = ~k - 1;
					}
					float t = Mathf.InverseLerp(lengths[k], lengths[k + 1], d);
					positions[i] = math.lerp(knots[k], knots[(k + 1) % knots.Length], t);
					for (int j = 0; j < i; j++)
					{
						closest = math.min(closest, math.distancesq(positions[i], positions[j]));
					}
				}
			}
			Assert.Greater(math.sqrt(closest), 5f);
		}

		[Test]
		public void IntersectingCurvesClipToIrregularTileBoundary()
		{
			Spline Line(params float3[] points)
			{
				return new Spline(points, TangentMode.AutoSmooth, false);
			}
			var streets = new[]
			{
				Line(new(288,0,336), new(373,0,336), new(470,0,356), new(555,0,336), new(672,0,336)),
				Line(new(288,0,528), new(376,0,528), new(483,0,491), new(551,0,516), new(672,0,528)),
				Line(new(432,0,192), new(432,0,300), new(411,0,407), new(437,0,521), new(432,0,672)),
				Line(new(528,0,192), new(528,0,293), new(543,0,411), new(522,0,511), new(528,0,672)),
				Line(new(288,0,432), new(364,0,432), new(451,0,412), new(534,0,432), new(672,0,432))
			};
			var district = new StreetLine(new float2[] { new(337,241), new(623,241), new(623,623), new(337,623) }, true);
			var input = new PcgPointCloud();
			for (int x = 4; x <= 6; x++)
			{
				for (int z = 3; z <= 6; z++)
				{
					if (x == 6 && z == 6)
					{
						continue;
					}
					input.Add(new PointData { Position = new float3(x * 96, 0, z * 96) });
					input.Attributes.Set("model", input.Count - 1, 1);
				}
			}
			var points = new PcgPointCloud();
			var settings = Settings();
			settings.Width = 12;
			settings.Sidewalk = 4.5f;
			settings.Setback = 1.5f;
			settings.LotSize = 65;
			var plan = StreetPlan.Build(settings, district, streets.Select(s => StreetLine.Sample(s, 3)).ToArray(), input, 0, points, CancellationToken.None);
			Assert.Greater(plan.Lots.Count, 10);
			Assert.Greater(points.Count, 80);
			CheckTraffic(plan, points, 5);
			Assert.IsFalse(plan.Lots.Regions.Any(r => r.Contains(new float2(576, 576))));
		}

		[Test]
		public void CancellationAndInvalidInputsPreventConstruction()
		{
			Assert.Throws<OperationCanceledException>(() => StreetPlan.Build(Settings(), District, Cross, null, 0, new PcgPointCloud(), new CancellationToken(true)));
			Assert.Throws<ArgumentException>(() => StreetPlan.Build(Settings(), Cross[0], Cross, null, 0, new PcgPointCloud(), CancellationToken.None));
			var settings = Settings();
			settings.LotSize = 0;
			Assert.Throws<ArgumentException>(() => StreetPlan.Build(settings, District, Cross, null, 0, new PcgPointCloud(), CancellationToken.None));
		}
	}
}

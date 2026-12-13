using System.Collections.Generic;
using System.Linq;
using System.Threading;
using NUnit.Framework;
using PCG.Points;
using Unity.Mathematics;
using UnityEngine;

namespace PCG.Geometry.Examples.Tests
{
	public sealed class WholeCityTests
	{
		[Test]
		public void CrossTownStreetsSupportTurnsCrossingsAndStreetFurniture()
		{
			var settings = new StreetNetworkNode
			{
				WholeCity = true,
				Width = 16,
				Sidewalk = 5,
				Parking = 1,
				Walkers = new List<int> { 21, 22 },
				Cars = new List<int> { 7 },
				Buildings = new List<int> { 9 },
				LampModel = 15,
				TreeModel = 8,
				BinModel = 17,
				SignModel = 19
			};
			var boundary = new StreetLine(new float2[]
			{
				new(-190,-190), new(190,-190), new(190,190), new(-190,190)
			}, true);
			var streets = new List<StreetLine>();
			foreach (int axis in new[] { -96, 0, 96 })
			{
				streets.Add(new StreetLine(new float2[] { new(-250, axis), new(250, axis) }, false));
				streets.Add(new StreetLine(new float2[] { new(axis, -250), new(axis, 250) }, false));
			}
			var output = new PcgPointCloud();
			var plan = StreetPlan.Build(settings, boundary, streets.ToArray(), null, 0, output, CancellationToken.None);
			var ids = Enumerable.Range(0, output.Count).Select(i => output.Attributes.Get<int>("model", i)).ToArray();
			CollectionAssert.IsSubsetOf(new[] { 7, 8, 9, 15, 17, 19, 21, 22 }, ids);
			Assert.GreaterOrEqual(plan.Lots.Count, 16);
			Assert.IsTrue(plan.Routes.All(path => path.Closed));
			Assert.IsTrue(plan.Routes.Any(r => r.Knots.Any(p => p.y > .14f) && r.Knots.Any(p => p.y < .08f)));
			Assert.IsTrue(plan.Routes.Any(r => r.Knots.All(p => p.y == 0) &&
				r.Knots.Max(p => p.x) - r.Knots.Min(p => p.x) > 80 && r.Knots.Max(p => p.z) - r.Knots.Min(p => p.z) > 80));
			var parked = Enumerable.Range(0, output.Count).Where(i => ids[i] == 7 && output.Attributes.Get<int>("route", i) < 0).ToArray();
			Assert.Greater(parked.Length, 0);
			foreach (int car in parked)
			{
				float gap = float.MaxValue;
				foreach (var lane in plan.Routes)
				{
					for (int i = 0; i < lane.Knots.Length; i++)
					{
						var a = lane.Knots[i].xz;
						var d = lane.Knots[(i + 1) % lane.Knots.Length].xz - a;
						var p = output[car].Position.xz - a;
						float t = math.saturate(math.dot(d, p) / math.max(math.lengthsq(d), .00001f));
						gap = math.min(gap, math.length(p - d * t));
					}
				}
				Assert.Greater(gap, 2.5f);
			}
			var props = Enumerable.Range(0, output.Count).Where(i => ids[i] is 8 or 15 or 17 or 19).ToArray();
			for (int i = 0; i < props.Length; i++)
			{
				for (int j = 0; j < i; j++)
				{
					Assert.GreaterOrEqual(math.distance(output[props[i]].Position, output[props[j]].Position), 5.999f);
				}
			}
		}

		[Test]
		public void DoubleCenterlinesLeaveJunctionsAndZebrasClear()
		{
			var settings = new StreetNetworkNode { WholeCity = true, Width = 16, Sidewalk = 5, WalkerModel = 21 };
			var boundary = new StreetLine(new float2[]
			{
				new(-190,-190), new(190,-190), new(190,190), new(-190,190)
			}, true);
			var streets = new[]
			{
				new StreetLine(new float2[] { new(-220, 0), new(220, 0) }, false),
				new StreetLine(new float2[] { new(0, -220), new(0, 220) }, false)
			};
			var plan = StreetPlan.Build(settings, boundary, streets, null, 0, new PcgPointCloud(), CancellationToken.None);
			var mesh = plan.Geometry;
			var materials = mesh.Attributes.GetColumn<int>(GeometryMesh.Surface);
			float area = 0;
			for (int i = 0; i < mesh.Count; i++)
			{
				if (materials.Values[i] != 9)
				{
					continue;
				}
				var a = mesh.Vertices[mesh.Triangles[i * 3]];
				var b = mesh.Vertices[mesh.Triangles[i * 3 + 1]];
				var c = mesh.Vertices[mesh.Triangles[i * 3 + 2]];
				if (a.y == .01f && b.y == .01f && c.y == .01f)
				{
					area += Vector3.Cross(b - a, c - a).magnitude * .5f;
				}
			}
			int zebras = plan.Routes.Count(r => r.Knots.Any(p => p.y == .012f));
			Assert.AreEqual(2, zebras);
			Assert.AreEqual((2 * (380 - 16 - 16) - zebras * 5.2f) * .27f, area, .5f);
		}

		[Test]
		public void LowPlantingFitsOpenParcelsAndRespectsTheBudget()
		{
			var settings = new StreetNetworkNode
			{
				WholeCity = true,
				LotSize = 82,
				TreeModel = 31,
				ShrubModel = 32
			};
			var boundary = new StreetLine(new float2[]
			{
				new(-350,-350), new(350,-350), new(350,350), new(-350,350)
			}, true);
			var sites = new PcgPointCloud();
			var plan = StreetPlan.Build(settings, boundary, System.Array.Empty<StreetLine>(), null, 0, sites, CancellationToken.None);
			var plants = Enumerable.Range(0, sites.Count).Where(i => sites.Attributes.Get<int>("model", i) == 32).ToArray();
			Assert.That(plants.Length, Is.InRange(1, 600));
			foreach (int i in plants)
			{
				var p = sites[i];
				var lot = plan.Lots.Regions.Single(r => r.Contains(p.Position.xz));
				var rotation = Quaternion.Euler(0, p.Angle, 0);
				foreach (int x in new[] { -1, 1 })
				{
					foreach (int z in new[] { -1, 1 })
					{
						var corner = rotation * new Vector3(x * 1.4f, 0, z * .9f) * p.Scale;
						Assert.IsTrue(lot.Contains(p.Position.xz + new float2(corner.x, corner.z)));
					}
				}
			}
		}

		[Test]
		public void ZebraRampsDescendInsideTheSidewalkAndStayOutsideAllLots()
		{
			var settings = new StreetNetworkNode
			{
				WholeCity = true,
				Width = 16,
				Sidewalk = 5,
				WalkerModel = 3
			};
			var boundary = new StreetLine(new float2[]
			{
				new(-70,-80), new(70,-80), new(70,80), new(-70,80)
			}, true);
			var road = new StreetLine(new float2[] { new(-110, 0), new(110, 0) }, false);
			var points = new PcgPointCloud();
			var plan = StreetPlan.Build(settings, boundary, new[] { road }, null, 0, points, CancellationToken.None);
			var crossing = plan.Routes.Single(r => r.Knots.Any(p => p.y == .012f));
			Assert.AreEqual(4, crossing.Knots.Count(p => p.y == .012f));
			foreach (var edge in crossing.Knots.Where(p => p.y == .012f))
			{
				Assert.AreEqual(8, math.abs(edge.z), .002f);
			}
			foreach (var p in crossing.Knots)
			{
				Assert.IsFalse(plan.Lots.Regions.Any(r => r.Contains(p.xz)));
			}
		}

		[Test]
		public void OuterInterchangeLaneReturnsViaTheStreetLevel()
		{
			var approaches = new DistrictApproaches { SurfaceLinks = true };
			foreach (var direction in new[] { Vector2Int.left, Vector2Int.right, Vector2Int.up, Vector2Int.down })
			{
				approaches.Register(Vector2.zero, direction, 5, 96);
			}
			var loop = approaches.RoundTrips(new[] { new Vector3(135.5f,14,10.5f), new Vector3(10.5f,7,135.5f) }, .222f);
			Assert.IsTrue(loop.Any(p => p.y == 0 && math.abs(p.x - 44) < .01f));
			Assert.IsTrue(loop.Any(p => p.y == 14));
			for (int i = 0; i < loop.Length; i++)
			{
				Assert.Greater(math.distance(loop[i], loop[(i + 1) % loop.Length]), .001f);
			}
		}
	}
}

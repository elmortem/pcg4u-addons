using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace PCG.Terrain.Tests
{
	public sealed class TerrainRouterTests
	{
		private static readonly Vector3 Size = new(640, 200, 640);

		private static RouteSettings Settings()
		{
			return new RouteSettings
			{
				Step = 10, MaxGrade = 0.2f, GradeCost = 3, TurnCost = 120, CrossingCost = 10, ReuseCost = 0.5f, Smoothing = 20, Spacing = 20
			};
		}

		private static TerrainHeights Ground(Func<float, float, float> height)
		{
			var data = new float[129, 129];
			for (int z = 0; z < 129; z++)
			{
				for (int x = 0; x < 129; x++)
				{
					data[z, x] = height(x * 5, z * 5) / Size.y;
				}
			}
			return new TerrainHeights(data, Vector3.zero, Size);
		}

		private static TerrainRouter Router(TerrainHeights ground, RouteSettings settings, params TerrainBrush[] obstacles)
		{
			var work = default(PcgTerrainWork);
			return new TerrainRouter(ground, Vector3.zero, Size, settings, obstacles, Array.Empty<TerrainBrush>(), ref work);
		}

		private static RoutePath Route(TerrainRouter router, params Vector3[] knots)
		{
			var work = default(PcgTerrainWork);
			return router.Route(knots, ref work);
		}

		[Test]
		public void SteepSlopeMakesALongerRouteWithinTheGrade()
		{
			var ground = Ground((x, _) => Mathf.Clamp((x - 220) * 0.6f, 0, 120));
			var start = new Vector3(40, 0, 320);
			var end = new Vector3(600, 120, 320);
			var path = Route(Router(ground, Settings()), start, end);
			Assert.AreEqual(start, path.Points[0]);
			Assert.AreEqual(end, path.Points[path.Points.Count - 1]);
			Assert.LessOrEqual(path.Grade, 0.2f);
			Assert.Greater(path.Length, 600);
		}

		[Test]
		public void ObstacleBlocksUnlessItContainsAKnot()
		{
			var ground = Ground((_, _) => 10);
			var middle = new Vector3(320, 10, 320);
			var obstacle = new TerrainBrush(middle, middle, 80, 80);
			var path = Route(Router(ground, Settings(), obstacle), new Vector3(100, 10, 320), new Vector3(540, 10, 320));
			foreach (var point in path.Points)
			{
				Assert.Greater(Vector3.Distance(point, middle), 65);
			}
			path = Route(Router(ground, Settings(), obstacle), new Vector3(100, 10, 320), middle);
			Assert.AreEqual(middle, path.Points[path.Points.Count - 1]);
			var wall = new List<TerrainBrush>();
			for (int z = 0; z <= 640; z += 40)
			{
				var point = new Vector3(320, 10, z);
				wall.Add(new TerrainBrush(point, point, 40, 40));
			}
			Assert.IsNull(Route(Router(ground, Settings(), wall.ToArray()), new Vector3(100, 10, 320), new Vector3(540, 10, 320)));
		}

		[Test]
		public void LaterRouteJoinsTheExistingTrunk()
		{
			var ground = Ground((_, _) => 10);
			var settings = Settings();
			settings.ReuseCost = 0.3f;
			var router = Router(ground, settings);
			Route(router, new Vector3(60, 10, 300), new Vector3(580, 10, 300));
			var path = Route(router, new Vector3(60, 10, 380), new Vector3(580, 10, 380));
			float nearest = float.MaxValue;
			foreach (var point in path.Points)
			{
				nearest = Math.Min(nearest, Math.Abs(point.z - 300));
			}
			Assert.Less(nearest, 12);
		}

		[Test]
		public void BranchKeepsTheHeightsOfTheSharedTrunk()
		{
			var ground = Ground((x, _) => Mathf.Clamp((x - 220) * 0.6f, 0, 120));
			var settings = Settings();
			settings.ReuseCost = 0.35f;
			var router = Router(ground, settings);
			var trunk = Route(router, new Vector3(40, 0, 320), new Vector3(600, 120, 320)).Points;
			var branch = Route(router, new Vector3(40, 0, 430), new Vector3(600, 120, 430));
			int shared = 0;
			foreach (var point in branch.Points)
			{
				float distance = float.MaxValue;
				float height = 0;
				for (int i = 1; i < trunk.Count; i++)
				{
					var span = trunk[i] - trunk[i - 1];
					float t = ((point.x - trunk[i - 1].x) * span.x + (point.z - trunk[i - 1].z) * span.z) / (span.x * span.x + span.z * span.z);
					var near = trunk[i - 1] + span * Mathf.Clamp01(t);
					float gap = new Vector2(point.x - near.x, point.z - near.z).magnitude;
					if (gap < distance)
					{
						distance = gap;
						height = near.y;
					}
				}
				if (distance < 1)
				{
					shared++;
				}
				if (distance < settings.Step)
				{
					Assert.LessOrEqual(Math.Abs(point.y - height), 0.05f + settings.MaxGrade * distance, $"{point} is {distance} m from the trunk");
				}
			}
			Assert.Greater(shared, 8);
			Assert.LessOrEqual(branch.Grade, settings.MaxGrade + 0.001f);
		}

		[Test]
		public void ImpossibleClimbReportsItsGrade()
		{
			var settings = Settings();
			settings.MaxGrade = 0.05f;
			var path = Route(Router(Ground((_, _) => 0), settings), new Vector3(300, 0, 300), new Vector3(340, 100, 300));
			Assert.Greater(path.Grade, 0.05f);
		}
	}
}

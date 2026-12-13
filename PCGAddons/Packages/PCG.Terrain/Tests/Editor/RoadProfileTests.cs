using System;
using System.Collections.Generic;
using System.Threading;
using NUnit.Framework;
using UnityEngine;

namespace PCG.Terrain.Tests
{
	public sealed class RoadProfileTests
	{
		[Test]
		public void OpenRoadKeepsAnchorsWidthsAndUnrelatedBrushes()
		{
			var a = new Vector3(0, 3, 0);
			var b = new Vector3(3, 15, 4);
			var c = new Vector3(6, 3, 8);
			var path = new List<TerrainBrush>
			{
				new TerrainBrush(c, b, 9, 10),
				new TerrainBrush(a, b, 2, 4),
				new TerrainBrush(b, c, 4, 6),
				new TerrainBrush(a, b, 10, 11)
			};
			var previous = path[0];
			var next = path[3];
			RoadProfile.Smooth(path, 1, false, 5, default, 3);
			Assert.AreEqual(previous, path[0]);
			Assert.AreEqual(next, path[3]);
			Assert.AreEqual(a, path[1].A);
			Assert.AreEqual(c, path[2].B);
			Assert.AreEqual(new Vector3(3, 11, 4), path[1].B);
			Assert.AreEqual(path[1].B, path[2].A);
			Assert.AreEqual(4, path[1].RadiusB);
			Assert.AreEqual(6, path[2].RadiusB);
		}

		[Test]
		public void UnequalSpacingKeepsAConstantGrade()
		{
			var path = Path(new Vector3(0, 5, 0), new Vector3(1, 6, 0), new Vector3(4, 9, 0),
				new Vector3(22, 27, 0), new Vector3(25, 30, 0));
			var original = path.ToArray();
			RoadProfile.Smooth(path, 0, false, 8, default);
			CollectionAssert.AreEqual(original, path);
		}

		[Test]
		public void ClosedRoadSmoothsAcrossTheSeamIndependentOfTheFirstKnot()
		{
			var a = new Vector3(0, 12, 0);
			var b = new Vector3(4, 0, 0);
			var c = new Vector3(4, 0, 4);
			var d = new Vector3(0, 0, 4);
			var first = Path(a, b, c, d, a);
			var shifted = Path(c, d, a, b, c);
			foreach (var path in new[] { first, shifted })
			{
				RoadProfile.Smooth(path, 0, true, 6, default);
				Assert.AreEqual(path[0].A, path[3].B);
			}
			Assert.That(first[0].A.y, Is.InRange(0f, 11f));
			Assert.AreEqual(first[1].A.y, first[3].A.y, .0001f);
			for (int i = 0; i < 4; i++)
			{
				Assert.AreEqual(first[i].A.y, shifted[(i + 2) % 4].A.y, .0001f);
			}
		}

		[Test]
		public void ZeroRadiusIsAnIdentityAndWorkCanBeCancelled()
		{
			var path = Path(Vector3.zero, Vector3.one, Vector3.forward);
			var original = path.ToArray();
			RoadProfile.Smooth(path, 0, false, 0, default);
			CollectionAssert.AreEqual(original, path);
			Assert.Throws<OperationCanceledException>(() => RoadProfile.Smooth(path, 0, false, 1,
				new PcgTerrainWork(new CancellationToken(true))));
		}

		private static List<TerrainBrush> Path(params Vector3[] points)
		{
			var path = new List<TerrainBrush>();
			for (int i = 1; i < points.Length; i++)
			{
				path.Add(new TerrainBrush(points[i - 1], points[i], 2, 2));
			}
			return path;
		}
	}
}

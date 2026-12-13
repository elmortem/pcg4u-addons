using System;
using System.Threading;
using System.Collections;
using Cysharp.Threading.Tasks;
using UnityEngine.TestTools;
using NUnit.Framework;
using PCG.Points;
using Unity.Mathematics;
using UnityEngine;

namespace PCG.Geometry.Examples.Tests
{
	public sealed class CrossingLayoutTests
	{
		private GameObject _prefab;

		[SetUp]
		public void Create()
		{
			_prefab = new GameObject("Test template");
		}

		[TearDown]
		public void Clear()
		{
			UnityEngine.Object.DestroyImmediate(_prefab);
		}

		private static StreetPlan Road(bool separate, PcgPointCloud output = null)
		{
			var settings = new StreetNetworkNode { WholeCity = true, SeparateMarkings = separate, Width = 12, Sidewalk = 5, WalkerModel = 7, TreeModel = 8, TreeSpacing = 10 };
			var boundary = new StreetLine(new float2[]
			{
				new(-80,-80), new(80,-80), new(80,80), new(-80,80)
			}, true);
			var axis = new StreetLine(new float2[] { new(-99, 0), new(99, 0) }, false);
			return StreetPlan.Build(settings, boundary, new[] { axis }, null, 0, output ?? new PcgPointCloud(), CancellationToken.None);
		}

		[Test]
		public void PrefabsReplacePaintAndAlignWithOppositeKerbs()
		{
			var road = Road(true);
			Assert.AreEqual(1, road.Crossings.Count);
			Assert.AreEqual(Road(false).Geometry.Count - (11 + 2) * 2, road.Geometry.Count);
			var markings = new PcgPointCloud();
			var poles = new PcgPointCloud();
			var config = new StreetCrossingsNode { CrossingPrefab = _prefab, SignalPrefab = _prefab, SignalScale = new Vector3(1, 1.2f, 1) };
			var batch = StreetCrossingsNodeExecutor.Build(config, road.Crossings, markings, poles, CancellationToken.None);
			Assert.AreEqual(2, poles.Count);
			Assert.AreEqual(.75f, markings.Attributes.Get<float3>("scale3", 0).x, .001f);
			Assert.AreEqual(1.2f, poles.Attributes.Get<float3>("scale3", 0).y, .001f);
			Assert.AreEqual(.142f, poles[0].Position.y, .001f);
			Assert.AreEqual(6.88f, math.abs(poles[0].Position.z), .001f);
			Assert.AreEqual(-poles[0].Position.z, poles[1].Position.z, .001f);
			var north = batch.PoleTransforms[0].rotation;
			var south = batch.PoleTransforms[1].rotation;
			Assert.AreEqual(180, Quaternion.Angle(north, south), .01f);
			Assert.AreEqual(1, Mathf.Abs(Vector3.Dot(north * Vector3.right, Vector3.forward)), .001f);
			Assert.Greater(Vector3.Dot(north * Vector3.right, poles[1].Position - poles[0].Position), 13);
		}

		[Test]
		public void TreeCrownsLeaveTheApproachVisible()
		{
			var points = new PcgPointCloud();
			var passage = Road(true, points).Crossings[0].Position;
			int count = 0;
			for (int i = 0; i < points.Count; i++)
			{
				if (points.Attributes.Get<int>("model", i) == 8)
				{
					float2 p = math.abs(points[i].Position.xz - passage.xz);
					Assert.Greater(math.distance(p, new float2(0, 9.4f)), 11.99f);
					count++;
				}
			}
			Assert.Greater(count, 4);
		}

		[UnityTest]
		public IEnumerator CrossingObjectsUseTheCityCameraLayer()
		{
			return UniTask.ToCoroutine(async () =>
			{
				var root = new GameObject("Road owner") { layer = 29 };
				var maker = root.AddComponent<SharedGroupMaker>();
				maker.Parent = root.transform;
				new GameObject("Lens").transform.SetParent(_prefab.transform);
				var config = new StreetCrossingsNode { SignalPrefab = _prefab, CrossingPrefab = _prefab };
				var layout = StreetCrossingsNodeExecutor.Build(config, Road(true).Crossings,
					new PcgPointCloud(), new PcgPointCloud(), CancellationToken.None);
				try
				{
					Assert.IsTrue(await maker.TryAdd("Test", "Crossings", new[] { layout }));
					var group = maker.Items[0];
					Assert.AreEqual(3, group.Objects.Count);
					foreach (var go in group.Objects)
					{
						Assert.AreEqual(root.layer, go.layer);
						Assert.AreEqual(root.layer, go.transform.GetChild(0).gameObject.layer);
					}
					await maker.Remove("Test");
					Assert.AreEqual(0, maker.Items.Count);
				}
				finally
				{
					UnityEngine.Object.DestroyImmediate(root);
				}
			});
		}

		[Test]
		public void MissingCrossingAndMismatchedPaintRequireCorrection()
		{
			var config = new StreetCrossingsNode { SignalPrefab = _prefab };
			void Build(bool separate)
			{
				StreetCrossingsNodeExecutor.Build(config, Road(separate).Crossings, new PcgPointCloud(),
					new PcgPointCloud(), CancellationToken.None);
			}
			Assert.Throws<ArgumentException>(() => Build(true));
			config.CrossingPrefab = _prefab;
			Assert.Throws<ArgumentException>(() => Build(false));
			config.WalkGreen = -1;
			Assert.Throws<ArgumentException>(() => Build(true));
		}
	}
}

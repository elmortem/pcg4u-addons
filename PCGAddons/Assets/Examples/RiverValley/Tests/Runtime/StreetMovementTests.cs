using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace PCG.Geometry.Examples.Tests
{
	public sealed class StreetMovementTests
	{
		private GameObject _root;
		private Mesh _mesh;
		private readonly StreetMovement _motion = new();

		[SetUp]
		public void Create()
		{
			_root = new GameObject("Traffic");
			_mesh = new Mesh
			{
				vertices = new[] { Vector3.zero, Vector3.right, Vector3.up },
				triangles = new[] { 0, 1, 2 }
			};
		}

		[TearDown]
		public void Clear()
		{
			Object.Destroy(_root);
			Object.Destroy(_mesh);
		}

		private RouteFollowers Add(TravelPath lane, float start, float speed, bool walk)
		{
			var nest = new GameObject("Group");
			nest.transform.SetParent(_root.transform);
			var subject = new GameObject("Agent");
			subject.transform.SetParent(nest.transform);
			var filter = subject.AddComponent<MeshFilter>();
			filter.sharedMesh = _mesh;
			var group = nest.AddComponent<RouteFollowers>();
			group.Paths = new[] { lane };
			group.Items = new[] { new TravelItem { Target = subject.transform, Filter = filter, Start = start } };
			group.Speed = speed;
			group.CurbHeight = .08f;
			group.Stride = walk ? .65f : 0;
			return group;
		}

		private static TravelPath Road()
		{
			return new TravelPath
			{
				Points = new[] { new Vector3(0, 0, -50), new Vector3(0, 0, 150) },
				Stations = new[] { 0f, 200f }
			};
		}

		private static TravelPath Walk()
		{
			return new TravelPath
			{
				Points = new[]
				{
					new Vector3(-8, .142f, 0), new Vector3(-6, .142f, 0),
					new Vector3(-5, .012f, 0), new Vector3(5, .012f, 0),
					new Vector3(6, .142f, 0), new Vector3(6, .142f, 30),
					new Vector3(-8, .142f, 30), new Vector3(-8, .142f, 0)
				},
				Stations = new[] { 0f, 2f, 3f, 13f, 14f, 44f, 58f, 88f }
			};
		}

		[UnityTest]
		public IEnumerator TrafficYieldsAndRestartsAfterPedestrianClearsLane()
		{
			var approaching = Add(Road(), 31, 9, false);
			var following = Add(Road(), 17, 9, false);
			var walker = Add(Walk(), 1, 1.4f, true);
			yield return null;
			_motion.Register(approaching);
			_motion.Register(following);
			_motion.Register(walker);
			bool stopped = false;
			for (int i = 0; i < 660; i++)
			{
				_motion.Advance(1f / 60);
				float front = approaching.Progress[0] - 19;
				float back = following.Progress[0] - 33;
				Assert.Greater(front - back, 5f);
				if (walker.Progress[0] < 8.8f)
				{
					Assert.Less(front, -3.5f);
					stopped |= approaching.Velocity[0] < .2f;
				}
			}
			Assert.IsTrue(stopped);
			Assert.Greater(walker.Progress[0], 14);
			Assert.Greater(approaching.Progress[0], 23);
			Assert.Greater(following.Progress[0], 24);
			_motion.Remove(approaching);
			_motion.Remove(following);
			_motion.Remove(walker);
		}

		[UnityTest]
		public IEnumerator PedestrianWaitsForVehicleInsideBrakingDistance()
		{
			var car = Add(Road(), 45, 9, false);
			var walker = Add(Walk(), 1, 1.4f, true);
			yield return null;
			_motion.Register(car);
			_motion.Register(walker);
			_motion.Advance(.83f);
			Assert.Less(walker.Progress[0], 1f);
			Assert.Greater(car.Progress[0], 7);
			_motion.Advance(2.3f);
			Assert.Greater(walker.Progress[0], 2.5f);
			_motion.Remove(car);
			_motion.Remove(walker);
		}

		[UnityTest]
		public IEnumerator StrideFollowsDistanceAndReusesPosesOnTheNextCycle()
		{
			_mesh.uv = new[] { Vector2.zero, Vector2.zero, Vector2.zero };
			_mesh.RecalculateNormals();
			var walker = Add(Walk(), 1, 1.3f, true);
			walker.BodyScale = 1;
			var camera = Camera.main;
			if (camera)
			{
				_root.transform.position = camera.transform.position;
			}
			yield return null;
			var filter = walker.Items[0].Filter;
			walker.Sample(0);
			var start = filter.sharedMesh;
			Assert.AreNotSame(_mesh, start);
			walker.Sample(.25f);
			Assert.AreNotSame(start, filter.sharedMesh);
			walker.Sample(1);
			Assert.AreSame(start, filter.sharedMesh);
			Object.Destroy(walker);
			yield return null;
			yield return null;
			Assert.IsFalse(start);
			Assert.AreSame(_mesh, filter.sharedMesh);
		}

		[Test]
		public void CrossingMaySpanOriginOfClosedPath()
		{
			var path = Walk();
			path.Points[0].y = .012f;
			path.Points[1].y = .012f;
			path.Points[7] = path.Points[0];
			var crossing = PedestrianCrossing.Collect(path, .08f);
			Assert.AreEqual(1, crossing.Length);
			Assert.AreEqual(58, crossing[0].Entry);
			Assert.AreEqual(44, crossing[0].Length);
		}

		[Test]
		public void WheelPoolReturnsBodyMeshAndSteersOnCurves()
		{
			var p = new Vector3(.8f, .36f, 1.3f);
			_mesh.vertices = new[] { p, p + Vector3.up * .3f, p + Vector3.forward * .3f };
			_mesh.uv = new[] { Vector2.zero, Vector2.up, Vector2.right };
			_mesh.RecalculateNormals();
			_mesh.RecalculateTangents();
			var route = Road();
			route.Points = new[] { Vector3.zero, Vector3.forward * 2, new Vector3(3, 0, 5) };
			route.Stations = new[] { 0f, 2f, 6.24f };
			var group = Add(route, 0, 2, false);
			var wheel = new WheelAnimation(_mesh, p, new[] { 0 }, new Material[1], 1);
			try
			{
				wheel.BeginFrame();
				wheel.Consider(0, 3);
				wheel.Pose(group.Items, group.Paths, new[] { .28f });
				var vehicle = group.Items[0].Target;
				Assert.AreEqual(4, vehicle.childCount);
				Assert.AreNotSame(_mesh, group.Items[0].Filter.sharedMesh);
				Assert.Greater(Quaternion.Angle(vehicle.GetChild(0).localRotation, vehicle.GetChild(2).localRotation), 10);
				Assert.Greater(Quaternion.Angle(Quaternion.identity, vehicle.GetChild(2).localRotation), 36);
				wheel.BeginFrame();
				wheel.Consider(0, 2500);
				wheel.Pose(group.Items, group.Paths, new[] { 5f });
				Assert.AreSame(_mesh, group.Items[0].Filter.sharedMesh);
				Assert.IsFalse(vehicle.GetChild(1).gameObject.activeSelf);
			}
			finally
			{
				wheel.Dispose();
			}
		}
	}
}

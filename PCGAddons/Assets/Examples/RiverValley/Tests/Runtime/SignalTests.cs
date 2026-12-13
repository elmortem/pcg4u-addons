using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace PCG.Geometry.Examples.Tests
{
	public sealed class SignalTests
	{
		private GameObject _root;
		private Mesh _mesh;
		private StreetMovement _movement;
		private SignalController _control;

		[SetUp]
		public void Create()
		{
			_root = new GameObject("Signal test");
			_mesh = new Mesh
			{
				vertices = new[] { Vector3.zero, Vector3.up, Vector3.right },
				triangles = new[] { 0, 1, 2 }
			};
			_movement = new StreetMovement();
		}

		[TearDown]
		public void Clear()
		{
			Object.Destroy(_root);
			Object.Destroy(_mesh);
		}

		private RouteFollowers Group(bool walking)
		{
			var go = new GameObject("Group");
			go.transform.SetParent(_root.transform);
			var subject = new GameObject("Subject");
			subject.transform.SetParent(go.transform);
			var filter = subject.AddComponent<MeshFilter>();
			filter.sharedMesh = _mesh;
			var group = go.AddComponent<RouteFollowers>();
			var road = new TravelPath
			{
				Points = new[] { Vector3.back * 34, Vector3.forward * 360 },
				Stations = new[] { 0f, 394f }
			};
			var path = new TravelPath
			{
				Points = new[]
				{
					new Vector3(-9, .14f, 0), new Vector3(-6, .14f, 0), new Vector3(-5, .012f, 0),
					new Vector3(5, .012f, 0), new Vector3(6, .14f, 0), new Vector3(35, .14f, 0)
				},
				Stations = new[] { 0f, 3f, 4f, 14f, 15f, 44f }
			};
			group.Paths = new[] { walking ? path : road };
			group.Items = new[] { new TravelItem { Target = subject.transform, Filter = filter } };
			group.CurbHeight = .08f;
			group.Speed = walking ? 1.2f : 9;
			group.Stride = walking ? .87f : 0;
			return group;
		}

		private CrossingSite Control(CrossingMode mode)
		{
			var controller = _root.AddComponent<SignalController>();
			controller.enabled = false;
			_control = controller;
			controller.Program = new SignalProgram { Mode = mode, Drive = 1, Amber = 1, AllRed = .6f, Walk = 2, Clear = 1, StopLine = 3.2f };
			var site = new CrossingSite { Center = Vector3.zero, Across = Vector3.right, Width = 10 };
			controller.Crossings = new[] { site };
			_movement.Register(controller);
			return site;
		}

		[UnityTest]
		public IEnumerator BothStreamsStopAndGreenWaitsForTheSlowWalker()
		{
			var car = Group(false);
			var walker = Group(true);
			yield return null;
			_movement.Register(car);
			_movement.Register(walker);
			var site = Control(CrossingMode.OnDemand);
			bool waited = false;
			bool amber = false;
			bool crossed = false;
			bool cleared = false;
			for (int k = 0; k < 1100; k++)
			{
				_movement.Advance(1f / 60);
				float distance = walker.Progress[0];
				if (!crossed && site.Phase != CrossingPhase.Walk)
				{
					Assert.Less(distance, 3);
					waited |= walker.Velocity[0] < .1f;
				}
				amber |= site.Phase == CrossingPhase.Amber;
				crossed |= site.Phase == CrossingPhase.Walk;
				if (distance >= 3 && distance < 15)
				{
					Assert.LessOrEqual(car.Progress[0], 34 - 5.84f);
					Assert.IsTrue(site.Phase == CrossingPhase.Walk || site.Phase == CrossingPhase.ClearWalkers);
					cleared |= site.Phase == CrossingPhase.ClearWalkers;
				}
			}
			Assert.IsTrue(waited && amber && crossed && cleared);
			Assert.Greater(car.Progress[0], 34);
		}

		[UnityTest]
		public IEnumerator NoNewEntryAtTheEndOfWalk()
		{
			var walker = Group(true);
			yield return null;
			_movement.Register(walker);
			var site = Control(CrossingMode.Timed);
			var timing = _control.Program;
			site.Offset = timing.Drive + timing.Amber + timing.AllRed + timing.Walk - .05f;
			site.ResetSignal(timing, true);
			Assert.AreEqual(CrossingPhase.Walk, site.Phase);
			walker.Progress[0] = 2.96f;
			_movement.Advance(.1f);
			Assert.AreEqual(CrossingPhase.ClearWalkers, site.Phase);
			Assert.Less(walker.Progress[0], 3);
		}

		[Test]
		public void TimedPhaseWaitsForCommittedCar()
		{
			var site = Control(CrossingMode.Timed);
			site.ResetSignal(_control.Program, false);
			for (int i = 0; i < 50; i++)
			{
				site.Passing = true;
				site.Advance(_control.Program, .1f);
			}
			Assert.AreEqual(CrossingPhase.ClearVehicles, site.Phase);
			site.Passing = false;
			for (int i = 0; i < 10; i++)
			{
				site.Advance(_control.Program, .1f);
			}
			Assert.AreEqual(CrossingPhase.Walk, site.Phase);
		}

		[Test]
		public void DemandWaitsForRequestAndShowsOnlyCompatibleSignals()
		{
			var site = Control(CrossingMode.OnDemand);
			var head = _root.AddComponent<CrossingHead>();
			GameObject Lamp()
			{
				var lamp = new GameObject("Lamp");
				lamp.transform.SetParent(_root.transform);
				return lamp;
			}
			head.Red = Lamp();
			head.Amber = Lamp();
			head.Green = Lamp();
			head.Walk = Lamp();
			head.Wait = Lamp();
			head.Request = Lamp();
			site.First = head;
			site.ResetSignal(_control.Program, false);
			_movement.Advance(20);
			Assert.IsTrue(head.Green.activeSelf && head.Wait.activeSelf);
			site.Call();
			Assert.IsTrue(head.Request.activeSelf);
			bool walked = false;
			for (int i = 0; i < 100; i++)
			{
				_movement.Advance(.1f);
				Assert.IsFalse(head.Green.activeSelf && head.Walk.activeSelf);
				Assert.AreNotEqual(head.Wait.activeSelf, head.Walk.activeSelf);
				walked |= head.Red.activeSelf && head.Walk.activeSelf;
			}
			Assert.IsTrue(walked);
			Assert.AreEqual(CrossingPhase.Vehicles, site.Phase);
		}
	}
}

using System;
using System.Linq;
using PCG.GraphModel;
using UnityEditor;
using NUnit.Framework;
using UnityEngine;

namespace PCG.Geometry.Examples.Tests
{
	public sealed class SkinAndTravelTests
	{
		[TestCase("Ink Car")]
		[TestCase("Taxi Car")]
		[TestCase("Ruby Car")]
		[TestCase("Pearl Car")]
		public void VehiclePanelsUseValidMaterialsAndFitTheLane(string key)
		{
			var model = AssetDatabase.LoadAssetAtPath<PcgSubGraph>($"Assets/Examples/Meridian/Graphs/{key}.asset");
			var palette = model.GraphData.Nodes.OfType<GeometryOutputNode>().Single(n => n.Name == key);
			var atlas = model.GraphData.Nodes.OfType<OptimizeGeometryNode>().Single(n => n.NodeId < 1900);
			var panels = model.GraphData.Nodes.OfType<SkinNode>().Where(n => n.NodeId < 1900).SelectMany(n => n.Patches).ToArray();
			Assert.IsNotEmpty(panels);
			foreach (var panel in panels)
			{
				int surface = atlas.Slots.Where(slot => slot.Source == panel.Surface).Select(slot => slot.Target).DefaultIfEmpty(panel.Surface).Single();
				Assert.That(surface - 6, Is.InRange(0, palette.ExtraMaterials.Count - 1));
				Assert.IsTrue(palette.ExtraMaterials[surface - 6]);
			}
			var mesh = SkinNodeExecutor.Build(panels, 1, new GeometryWork());
			Assert.Less(mesh.Vertices.Max(v => Mathf.Abs(v.x)), 1.3f);
			Assert.Less(mesh.Vertices.Max(v => Mathf.Abs(v.z)), 2.5f);
			Assert.LessOrEqual(mesh.Vertices.Min(v => v.y), .001f);
			Assert.GreaterOrEqual(mesh.Vertices.Min(v => v.y), -.001f);
		}

		[Test]
		public void SmoothGridKeepsControlPointsAndWinding()
		{
			var patch = new SkinPatch
			{
				Columns = 2, Surface = 7, USteps = 3, VSteps = 4,
				Points = new[] { Vector3.zero, Vector3.right, Vector3.up, Vector3.one }
			};
			var mesh = SkinNodeExecutor.Build(new[] { patch }, 2, new GeometryWork());
			Assert.AreEqual(20, mesh.Vertices.Length);
			Assert.AreEqual(24, mesh.Count);
			Assert.AreEqual(Vector3.one * 2, mesh.Vertices[^1]);
			Assert.AreEqual(7, mesh.Attributes.Get<int>(GeometryMesh.Surface, 23));
			patch.Reverse = true;
			var reverse = SkinNodeExecutor.Build(new[] { patch }, 2, new GeometryWork());
			Assert.AreEqual(mesh.Triangles[1], reverse.Triangles[2]);
			patch.Columns = 3;
			Assert.Throws<ArgumentException>(() => SkinNodeExecutor.Build(new[] { patch }, 2, new GeometryWork()));
		}

		[Test]
		public void ThroughTrafficReturnsOverTheApproachesEvenOnAnAsymmetricGrid()
		{
			var network = new DistrictApproaches();
			var center = new Vector2(-110, 85);
			network.Register(center, Vector2Int.right, 6, 96);
			network.Register(center, Vector2Int.left, 3, 96);
			network.Register(center, Vector2Int.up, 4, 96);
			network.Register(center, Vector2Int.down, 8, 96);
			var east = network.Straight(true, 6, 14, .22f);
			Assert.AreEqual(418, east[0].x);
			Assert.AreEqual(79, east[0].z);
			Assert.AreEqual(-350, east[^1].x);
			Assert.AreEqual(79, east[^1].z);
			var circuits = network.RoundTrips(new[] { new Vector3(135, 14, 10), new Vector3(10, 7, 135) }, .22f);
			Assert.AreEqual(124, circuits.Length);
			for (int i = 0; i < circuits.Length; i++)
			{
				Vector3 a = circuits[i];
				Vector3 b = circuits[(i + 1) % circuits.Length];
				if (Vector3.Distance(a, b) > 200)
				{
					Assert.AreEqual(a.y, b.y, .0001f);
					Assert.IsTrue(Mathf.Abs(a.z - b.z) < .001f || Mathf.Abs(a.x - b.x) < .001f);
				}
			}
		}

		[Test]
		public void TravelUsesDistanceAndWrapsInBothDirections()
		{
			var route = new TravelPath
			{
				Points = new[] { Vector3.zero, Vector3.right * 2, new Vector3(2, 0, 5) },
				Stations = new[] { 0f, 2f, 7f }
			};
			route.Evaluate(11, out var p, out var q);
			Assert.AreEqual(new Vector3(2, 0, 2), p);
			Assert.AreEqual(Vector3.forward, q * Vector3.forward);
			route.Evaluate(-6, out var reverse, out _);
			Assert.AreEqual(Vector3.right, reverse);
			route.Evaluate(1.999f, out _, out var approaching);
			route.Evaluate(2.001f, out _, out var leaving);
			Assert.Less(Quaternion.Angle(approaching, leaving), .2f);
		}
	}
}

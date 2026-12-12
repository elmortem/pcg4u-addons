using System;
using System.Linq;
using System.Threading;
using NUnit.Framework;
using PCG.GraphModel;
using UnityEditor;
using UnityEngine;

namespace PCG.Geometry.Examples.Tests
{
	public sealed class RiverValleyTests
	{
		private static GeometryMesh Patch()
		{
			return HeightPatch.Build(Vector3.zero, new Vector2(8, 8), 8, 0, new[]
			{
				new HeightBand { Center = new Vector2(2, 0), Size = new Vector2(3.9f, 10), Surface = 1 }
			}, new GeometryWork());
		}

		[Test]
		public void SurfaceTransitionIsContinuousAndRetainsPureInterior()
		{
			var grid = Patch();
			var layers = new[] { new[] { 1 }, Array.Empty<int>(), Array.Empty<int>() };
			var weights = BlendGroundNodeExecutor.Blend(grid, layers, 2, new GeometryWork());
			Assert.AreEqual(81, weights.Length);
			Assert.AreEqual(0, weights[36].r);
			Assert.AreEqual(255, weights[44].r);
			Assert.Greater(weights.Skip(36).Take(9).Count(c => c.r > 0 && c.r < 255), 2);
			Assert.IsTrue(weights.All(c => c.g == 0 && c.b == 0 && c.a == 255));
			CollectionAssert.AreEqual(weights, BlendGroundNodeExecutor.Blend(grid, layers, 2, new GeometryWork()));
		}

		[Test]
		public void InvalidChannelsAndCancellationStopWork()
		{
			var grid = Patch();
			var duplicate = new[] { new[] { 1 }, new[] { 1 }, Array.Empty<int>() };
			Assert.Throws<ArgumentException>(() => BlendGroundNodeExecutor.Blend(grid, duplicate, 2, new GeometryWork()));
			duplicate[0][0] = 3;
			Assert.Throws<OperationCanceledException>(() => BlendGroundNodeExecutor.Blend(grid, duplicate, 2, new GeometryWork(new CancellationToken(true))));
		}

		[Test]
		public void HorizonUsesOriginalEdgeAndFacesUp()
		{
			var grid = Patch();
			var extended = ExtendGroundNodeExecutor.Extend(grid, 3, 20, 5, .03f, 37, 83, new GeometryWork());
			Assert.AreEqual(81 + 3 * 32, extended.Vertices.Length);
			Assert.AreEqual(grid.Count + 6 * 32, extended.Count);
			CollectionAssert.AreEqual(grid.Vertices, extended.Vertices.Take(81));
			for (int i = grid.Triangles.Length; i < extended.Triangles.Length; i += 3)
			{
				var a = extended.Vertices[extended.Triangles[i]];
				var b = extended.Vertices[extended.Triangles[i + 1]];
				var c = extended.Vertices[extended.Triangles[i + 2]];
				Assert.Greater(Vector3.Cross(b - a, c - a).y, 0);
			}
		}

		[TestCase("Valley")]
		[TestCase("Inlet")]
		public void GroundUsesLayeredNormalsAndOneConnectedHorizon(string name)
		{
			var graph = AssetDatabase.LoadAssetAtPath<PcgSubGraph>("Assets/Examples/RiverValley/Graphs/" + name + ".asset").GraphData;
			var blend = graph.Nodes.OfType<BlendGroundNode>().Single();
			var horizon = graph.Nodes.OfType<ExtendGroundNode>().Single();
			var patch = graph.Nodes.OfType<HeightPatchNode>().Single();
			Assert.IsTrue(graph.Edges.Any(e => e.FromNodeId == patch.NodeId && e.ToNodeId == horizon.NodeId));
			Assert.IsTrue(graph.Edges.Any(e => e.FromNodeId == horizon.NodeId && e.ToNodeId == blend.NodeId));
			Assert.IsTrue(blend.Material.IsKeywordEnabled("_LAYER_MASK_VERTEX_COLOR_MUL"));
			Assert.IsTrue(blend.Material.IsKeywordEnabled("_LAYEREDLIT_4_LAYERS"));
			for (int i = 0; i < 4; i++)
			{
				Assert.IsTrue(blend.Material.IsKeywordEnabled("_NORMALMAP" + i));
				Assert.IsNotNull(blend.Material.GetTexture("_NormalMap" + i));
			}
		}
	}
}

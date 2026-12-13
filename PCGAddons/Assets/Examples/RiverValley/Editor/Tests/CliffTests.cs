using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace PCG.Geometry.Examples.Tests
{
	public sealed class CliffTests
	{
		[Test]
		public void EveryCliffLodIsAClosedOutwardFacingSolid()
		{
			var root = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Examples/Oxbow/Cliff.prefab");
			var lods = root.GetComponent<LODGroup>().GetLODs();
			Assert.AreEqual(3, lods.Length);
			int previous = int.MaxValue;
			foreach (var lod in lods)
			{
				Assert.AreEqual(1, lod.renderers.Length);
				var renderer = lod.renderers[0];
				Assert.Greater(renderer.localToWorldMatrix.determinant, 0f);
				Assert.AreEqual(0f, renderer.sharedMaterial.GetFloat("_DoubleSidedEnable"));
				var mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
				var indices = mesh.triangles;
				Assert.Less(indices.Length, previous);
				previous = indices.Length;
				var vertices = mesh.vertices;
				var edges = new HashSet<(int, int)>();
				double volume = 0;
				for (int i = 0; i < indices.Length; i += 3)
				{
					int a = indices[i], b = indices[i + 1], c = indices[i + 2];
					if (!edges.Add((a, b)) || !edges.Add((b, c)) || !edges.Add((c, a)))
					{
						Assert.Fail($"{mesh.name} has a repeated directed edge at triangle {i / 3}");
					}
					var normal = Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]);
					if (normal.sqrMagnitude <= 0)
					{
						Assert.Fail($"{mesh.name} has a degenerate triangle at {i / 3}");
					}
					volume += Vector3.Dot(vertices[a], normal);
				}
				foreach (var edge in edges)
				{
					if (!edges.Contains((edge.Item2, edge.Item1)))
					{
						Assert.Fail($"{mesh.name} is open at {edge}");
					}
				}
				Assert.Greater(volume, 0, mesh.name);
			}
		}
	}
}

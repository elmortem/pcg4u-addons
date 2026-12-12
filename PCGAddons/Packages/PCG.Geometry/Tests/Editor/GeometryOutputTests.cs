using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using PCG.Exec;
using PCG.GraphModel;
using PCG.Instances;
using PCG.Sweep;
using UnityEngine;
using UnityEngine.TestTools;

namespace PCG.Geometry.Tests
{
	public sealed class GeometryOutputTests
	{
		[UnityTest]
		public IEnumerator DataOnlyKeepsThePortAndRemovesOnlyItsOwnInstances()
		{
			return UniTask.ToCoroutine(async () =>
			{
				var host = new GeometryTestHost();
				var graph = new PcgExecGraph { Host = host };
				graph.Bind(new PcgGraphData(), "geometry-output");
				var source = (ExtrudeProfileNodeExecutor)graph.GetExecutor(graph.AddNode(typeof(ExtrudeProfileNode), Vector2.zero));
				var output = (GeometryOutputNodeExecutor)graph.GetExecutor(graph.AddNode(typeof(GeometryOutputNode), Vector2.zero));
				Assert.IsTrue(graph.Connect(source.GetOutputPort("Geometry"), output.GetInputPort("Geometry")));
				var profile = SweepProfileBuilder.Build(ProfileShape.Rectangle, 2f, 2f, 4, null, true, null);
				source.Geometry.Value = ProfileSolids.Extrude(profile, 1f, 0, 0, 1, true, new GeometryWork());

				await host.AddInstances("unrelated", null, new InstanceData[] { new MeshInstanceData() });
				var signature = new[] { typeof(PcgExecGraph) };
				if (typeof(PcgComputeSystem).GetMethod("EnterGenerate", signature) == null)
				{
					signature = Type.EmptyTypes;
				}
				var enter = typeof(PcgComputeSystem).GetMethod("EnterGenerate", signature);
				var exit = typeof(PcgComputeSystem).GetMethod("ExitGenerate", signature);
				var args = signature.Length == 0 ? Array.Empty<object>() : new object[] { graph };
				enter.Invoke(null, args);
				try
				{
					await output.ComputeAsync(CancellationToken.None);
					Assert.AreEqual(2, host.ObjectsCount);
					output.Data.DataOnly = true;
					await output.ComputeAsync(CancellationToken.None);
					Assert.AreEqual(1, host.ObjectsCount);
					Assert.IsTrue(host.HasOwnedObjects("unrelated"));
					Assert.AreEqual(1, output.Results.Value.Count);
					Assert.AreEqual(0, host.Depth);
				}
				finally
				{
					exit.Invoke(null, args);
					source.ReleaseOutputs();
					output.ReleaseOutputs();
				}
			});
		}

		[Test]
		public void MaterialSectionsPartitionAllTriangles()
		{
			var profile = SweepProfileBuilder.Build(ProfileShape.Rectangle, 2f, 2f, 4, null, true, null);
			var mesh = ProfileSolids.Extrude(profile, 1f, 0, 0, 1, true, new GeometryWork());
			var groups = GeometryMaterials.Group(mesh, new[] { 0, 1, 0, 0, 0, 0 }, new GeometryWork());
			Assert.AreEqual(24, groups[0].Length);
			Assert.AreEqual(12, groups[1].Length);
			var target = new List<MeshInstanceData>();
			GeometryMaterials.Append(target, mesh, "Geometry", false, new Material[6], groups);
			var field = typeof(MeshInstanceData).GetField("Sections");
			if (field == null)
			{
				Assert.AreEqual(2, target.Count);
				Assert.AreEqual(mesh.Triangles.Length, target[0].Triangles.Length + target[1].Triangles.Length);
			}
			else
			{
				Assert.AreEqual(1, target.Count);
				var sections = (Array)field.GetValue(target[0]);
				Assert.AreEqual(2, sections.Length);
				for (int i = 0; i < sections.Length; i++)
				{
					var entry = sections.GetValue(i);
					Assert.AreEqual(groups[i], entry.GetType().GetField("Triangles").GetValue(entry));
				}
			}
		}
	}
}

using System.Linq;
using NUnit.Framework;
using PCG.Exec;
using PCG.GraphModel;
using UnityEngine;

namespace PCG.Terrain.Tests
{
	public sealed class TerrainUpgradeTests
	{
		[TestCase(false)]
		[TestCase(true)]
		public void FormatOnePreservesOutputAssignmentAndWriteMode(bool applyDuringGeneration)
		{
			var registry = PcgGraphUpgradeRegistry.Default;
			var data = new PcgGraphData();
			var graph = new PcgExecGraph();
			graph.Bind(data, "terrain-upgrade");
			var destination = new TerrainData();
			try
			{
				var stack = (TerrainStackSourceNode)graph.AddNode(typeof(TerrainStackSourceNode), Vector2.zero);
				var output = (TerrainTilesOutputNode)graph.AddNode(typeof(TerrainTilesOutputNode), Vector2.zero);
				var result = graph.AddNode(typeof(ResultNode), Vector2.zero);
				var writer = graph.GetExecutor(output);
				Assert.IsTrue(graph.Connect(graph.GetExecutor(stack).GetOutputPort("Tile"), writer.GetInputPort("Tiles")));
				if (applyDuringGeneration)
				{
					output.SingleOutput = destination;
					Assert.IsTrue(graph.Connect(writer.GetOutputPort("ApplyOnGenerate"), graph.GetExecutor(result).GetInputPort("Instances")));
				}
				else
				{
					stack.HeightOutput = destination;
				}
				var edges = data.Edges.ToArray();
				PcgGraphUpgrade.StampCurrent(data, registry);
				var version = data.LibraryVersions.Single(v => v.Library == "com.elmortem.pcg.terrain");
				version.Format = 1;
				version.Version = "0.1.1";

				var report = PcgGraphUpgrade.Run(data, null, registry, false);
				Assert.IsTrue(report.Changed);
				Assert.IsEmpty(report.Errors);
				Assert.AreEqual(2, version.Format);
				Assert.AreEqual(registry.GetPackageVersion(version.Library), version.Version);
				Assert.AreSame(applyDuringGeneration ? null : destination, stack.HeightOutput);
				Assert.AreSame(applyDuringGeneration ? destination : null, output.SingleOutput);
				CollectionAssert.AreEqual(edges, data.Edges);
				StringAssert.Contains(applyDuringGeneration ? "Apply On Generate" : "manual Apply Tiles", report.Messages.Single());
				Assert.IsFalse(PcgGraphUpgrade.Run(data, null, registry, false).Changed);
			}
			finally
			{
				Object.DestroyImmediate(destination);
			}
		}
	}
}

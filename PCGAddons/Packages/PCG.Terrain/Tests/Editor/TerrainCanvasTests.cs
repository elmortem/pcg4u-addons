using System.Collections;
using System.Threading;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using PCG.Exec;
using PCG.GraphModel;
using UnityEngine;
using UnityEngine.TestTools;

namespace PCG.Terrain.Tests
{
	public sealed class TerrainCanvasTests
	{
		[UnityTest]
		public IEnumerator FlatCanvasFeedsLayersAndResamplesTheResult()
		{
			return UniTask.ToCoroutine(async () =>
			{
				var graph = new PcgExecGraph();
				graph.Bind(new PcgGraphData(), "terrain-canvas");
				try
				{
					var canvas = Add<TerrainCanvasNode>();
					canvas.Offset = new Vector3(-256, -20, -256);
					canvas.Size = new Vector3(512, 100, 512);
					canvas.Level = 5;
					canvas.HeightResolution = 129;
					canvas.PaintResolution = 64;
					var hill = Add<StampAroundPointsNode>();
					hill.Radius = 80;
					hill.Height = 30;
					hill.Irregularity = 0;
					hill.Profile = AnimationCurve.EaseInOut(0, 1, 1.5f, 0);
					var stack = Add<TerrainStackSourceNode>();
					var fine = Add<TerrainCanvasNode>();
					fine.HeightResolution = 257;
					fine.PaintResolution = 128;
					Connect(canvas, "Tile", hill, "PreviousTile");
					Connect(canvas, "Tile", stack, "PreviousTile");
					Connect(hill, "Layer", stack, "Layers");
					Connect(stack, "Tile", fine, "PreviousTile");
					foreach (var node in new PcgNode[] { canvas, hill, stack, fine })
					{
						await graph.GetExecutor(node).ComputeAsync(CancellationToken.None);
					}
					var flat = ((TerrainCanvasNodeExecutor)graph.GetExecutor(canvas)).Surface.Value;
					Assert.AreEqual(129, flat.heightmapResolution);
					Assert.AreEqual(25, flat.GetHeight(64, 64), 0.02f);
					var executor = (TerrainCanvasNodeExecutor)graph.GetExecutor(fine);
					var result = executor.Surface.Value;
					Assert.IsNotNull(result, executor.NodeInfo);
					Assert.AreEqual(257, result.heightmapResolution);
					Assert.AreEqual(128, result.alphamapResolution);
					Assert.AreEqual(new Vector3(512, 100, 512), result.size);
					Assert.AreEqual(new Vector3(-256, -20, -256), executor.Origin.Value);
					Assert.AreEqual(55, result.GetHeight(128, 128), 0.05f);
					Assert.AreEqual(25, result.GetHeight(0, 0), 0.02f);
					Assert.IsTrue(executor.Tile.Value.IsCurrent);
				}
				finally
				{
					foreach (var executor in graph.Executors)
					{
						executor.ReleaseOutputs();
					}
				}

				T Add<T>() where T : PcgNode
				{
					return (T)graph.AddNode(typeof(T), Vector2.zero);
				}

				void Connect(PcgNode from, string output, PcgNode to, string input)
				{
					graph.Connect(graph.GetExecutor(from).GetOutputPort(output), graph.GetExecutor(to).GetInputPort(input));
				}
			});
		}
	}
}

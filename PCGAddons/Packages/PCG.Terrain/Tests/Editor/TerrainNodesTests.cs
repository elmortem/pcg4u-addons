using System.Collections;
using System.Threading;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using PCG.Attributes;
using PCG.Exec;
using PCG.GraphModel;
using PCG.Noises;
using PCG.Splines;
using PCG.Terrains;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Splines;
using UnityEngine.TestTools;

namespace PCG.Terrain.Tests
{
	public sealed class TerrainNodesTests
	{
		[UnityTest]
		public IEnumerator NoiseStampRouteAndSplitWorkInOneGraph()
		{
			return UniTask.ToCoroutine(async () =>
			{
				var graph = new PcgExecGraph();
				graph.Bind(new PcgGraphData(), "terrain-world");
				var terrain = new TerrainData { heightmapResolution = 129, alphamapResolution = 128, size = new Vector3(512, 100, 512) };
				var flat = new float[129, 129];
				for (int z = 0; z < 129; z++)
				{
					for (int x = 0; x < 129; x++)
					{
						flat[z, x] = 0.5f;
					}
				}
				terrain.SetHeights(0, 0, flat);
				var origin = new Vector3(-256, -40, -256);
				try
				{
					var noise = Add<SimplexNoiseNode>();
					noise.Noise.Scale = 1;
					var hills = Add<HeightsByNoiseNode>();
					hills.Terrain = terrain;
					hills.Offset = origin;
					hills.Amplitude = 16;
					var stamp = Add<StampAroundPointsNode>();
					stamp.Terrain = terrain;
					stamp.Offset = origin;
					stamp.Center = new Vector3(0, 0, 0);
					stamp.Stage = 1;
					stamp.Radius = 60;
					var stack = Add<TerrainStackSourceNode>();
					stack.Terrain = terrain;
					stack.TerrainOffset = origin;
					var line = Add<SplineNode>();
					var rough = new Spline();
					rough.Add(new BezierKnot(new float3(-200, 10, -200)), TangentMode.Linear);
					rough.Add(new BezierKnot(new float3(200, 10, 200)), TangentMode.Linear);
					line.Splines.Add(rough);
					var route = Add<TerrainRouteNode>();
					route.MaxGrade = 0.5f;
					var split = Add<TerrainSplitNode>();
					split.Columns = 2;
					split.Rows = 2;
					Connect(noise, "Result", hills, "Noise");
					Connect(hills, "Layer", stack, "Layers");
					Connect(stamp, "Layer", stack, "Layers");
					Connect(stack, "Tile", route, "PreviousTile");
					Connect(line, "Results", route, "Lines");
					Connect(stack, "Tile", split, "PreviousTile");
					graph.RecomputeAllVersions(true);
					int version = graph.GetExecutor(split).EffectiveVersion;
					foreach (var node in new PcgNode[] { noise, hills, stamp, stack, line, route, split })
					{
						await graph.GetExecutor(node).ComputeAsync(CancellationToken.None);
					}
					graph.RecomputeAllVersions(true);
					Assert.AreEqual(version, graph.GetExecutor(split).EffectiveVersion);
					var routed = (TerrainRouteNodeExecutor)graph.GetExecutor(route);
					Assert.AreEqual(1, routed.Routes.Value.Count, routed.NodeInfo);
					Assert.IsTrue(routed.Valid.Value, routed.NodeInfo);
					var table = new PcgAttributeSet();
					table.AddRow();
					table.Set("start", 0, new float3(-200, 0, 150));
					table.Set("end", 0, new float3(200, 0, 150));
					table.Set("socket", 0, 7);
					var source = Add<TableTestNode>();
					Connect(source, "Table", route, "Links");
					route.SnapEnds = true;
					((TableTestNodeExecutor)graph.GetExecutor(source)).Table.Value = table;
					await routed.ComputeAsync(CancellationToken.None);
					Assert.AreEqual(2, routed.Routes.Value.Count, routed.NodeInfo);
					Assert.AreEqual(7, routed.Routes.Value.Attributes.Get<int>("socket", 1));
					Assert.AreEqual(7, routed.Table.Value.Get<int>("socket", 1));
					Assert.AreEqual(routed.Routes.Value.Attributes.Get<float>("length", 1), routed.Table.Value.Get<float>("length", 1));
					Assert.AreEqual(((TerrainStackSourceNodeExecutor)graph.GetExecutor(stack)).Surface.Value.GetInterpolatedHeight(56f / 512, 406f / 512) - 40,
						routed.Routes.Value.Attributes.Get<float3>("start", 1).y, 0.05f);
					var tiles = (TerrainSplitNodeExecutor)graph.GetExecutor(split);
					Assert.AreEqual(4, tiles.Count.Value);
					var elements = tiles.Tiles.Collection.Elements;
					Assert.AreEqual(4, elements.Count);
					var left = (PcgTerrainSource)elements[0].Data;
					var right = (PcgTerrainSource)elements[1].Data;
					Assert.AreEqual(1, elements[1].DataAttributes.GetColumn<int>("tileX").Values[0]);
					Assert.AreEqual(65, left.Data.heightmapResolution);
					Assert.AreEqual(new float3(0, -40, -256), right.Origin);
					var a = left.Data.GetHeights(64, 0, 1, 65);
					var b = right.Data.GetHeights(0, 0, 1, 65);
					var surface = ((TerrainStackSourceNodeExecutor)graph.GetExecutor(stack)).Surface.Value.GetHeights(64, 0, 1, 65);
					for (int z = 0; z < 65; z++)
					{
						Assert.AreEqual(a[z, 0], b[z, 0]);
						Assert.AreEqual(surface[z, 0], a[z, 0], 1e-4f);
					}
					split.HeightResolution = 257;
					await tiles.ComputeAsync(CancellationToken.None);
					Assert.IsTrue(left.Data == null);
					elements = tiles.Tiles.Collection.Elements;
					var fine = (PcgTerrainSource)elements[0].Data;
					var fineRight = (PcgTerrainSource)elements[1].Data;
					Assert.AreEqual(257, fine.HeightmapResolution);
					var c = fine.Data.GetHeights(256, 0, 1, 257);
					var d = fineRight.Data.GetHeights(0, 0, 1, 257);
					for (int z = 0; z < 257; z++)
					{
						Assert.AreEqual(c[z, 0], d[z, 0]);
					}
					tiles.ReleaseOutputs();
					Assert.IsTrue(fine.Data == null);
				}
				finally
				{
					foreach (var executor in graph.Executors)
					{
						executor.ReleaseOutputs();
					}
					Object.DestroyImmediate(terrain);
				}

				T Add<T>() where T : PcgNode
				{
					return (T)graph.AddNode(typeof(T), Vector2.zero);
				}

				void Connect(PcgNode from, string output, PcgNode to, string input)
				{
					Assert.IsTrue(graph.Connect(graph.GetExecutor(from).GetOutputPort(output), graph.GetExecutor(to).GetInputPort(input)), output + " " + input);
				}
			});
		}
	}
}

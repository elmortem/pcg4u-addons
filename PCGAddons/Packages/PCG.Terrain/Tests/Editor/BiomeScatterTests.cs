using System.Collections;
using System.Diagnostics;
using System.Threading;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using PCG.Exec;
using PCG.GraphModel;
using PCG.Points;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.TestTools;

namespace PCG.Terrain.Tests
{
	public sealed class BiomeScatterTests
	{
		private PcgExecGraph _graph;
		private TerrainData _terrain;
		private BiomeScatterNode _node;
		private BiomeScatterNodeExecutor _executor;

		[SetUp]
		public void Open()
		{
			_graph = new PcgExecGraph();
			_graph.Bind(new PcgGraphData(), "terrain-biome");
			_terrain = new TerrainData { heightmapResolution = 65, alphamapResolution = 64, size = new Vector3(64, 32, 32) };
			_node = (BiomeScatterNode)_graph.AddNode(typeof(BiomeScatterNode), Vector2.zero);
			_node.Surface = _terrain;
			_node.Offset = new Vector3(32, -8, -8);
			_node.Spacing = 1;
			_executor = (BiomeScatterNodeExecutor)_graph.GetExecutor(_node);
		}

		[TearDown]
		public void Close()
		{
			foreach (var executor in _graph.Executors)
			{
				executor.ReleaseOutputs();
			}
			Object.DestroyImmediate(_terrain);
		}

		[UnityTest]
		public IEnumerator ProjectsStackSurfaceAndPreservesCandidateAttributes()
		{
			return UniTask.ToCoroutine(async () =>
			{
				var heights = new float[65, 65];
				for (int z = 0; z <= 64; z++)
				{
					for (int x = 0; x <= 64; x++)
					{
						heights[z, x] = x / 64f;
					}
				}
				_terrain.SetHeights(0, 0, heights);
				_terrain.SetHoles(35, 20, new bool[1, 1]);
				var stack = (TerrainStackSourceNode)_graph.AddNode(typeof(TerrainStackSourceNode), Vector2.zero);
				stack.Terrain = _terrain;
				stack.TerrainOffset = _node.Offset;
				_node.Surface = null;
				_node.Offset = default;
				var source = (TerrainStackSourceNodeExecutor)_graph.GetExecutor(stack);
				Assert.IsTrue(_graph.Connect(source.GetOutputPort("Surface"), _executor.GetInputPort("Surface")));
				Assert.IsTrue(_graph.Connect(source.GetOutputPort("Offset"), _executor.GetInputPort("Offset")));
				_node.SunAzimuth = 270;
				_node.Candidates = new PcgPointCloud();
				Site(56, 2);
				Site(38, 2);
				Site(67.2f, 2.1f);
				Site(57, 5, 0);
				Site(128, 3);
				_node.Candidates.Attributes.Set("tag", 0, 77);
				_node.Rules[0] = new BiomeRule
				{
					Height = new Vector2(1, 16), Slope = new Vector2(26, 27), Exposure = new Vector2(.4f, .5f),
					Weight = 1, RootOffset = -.2f, AlignToSlope = true, YawOffset = 5, UseSurfaceNormal = true,
					Scale = Vector2.one * 1.5f, ModelId = 18
				};
				await source.ComputeAsync(CancellationToken.None);
				await _executor.ComputeAsync(CancellationToken.None);
				var points = _executor.Points.Value;
				Assert.AreEqual(1, points.Count);
				Assert.AreEqual(18, points.Attributes.Get<int>("model", 0));
				Assert.AreEqual(77, points.Attributes.Get<int>("tag", 0));
				Assert.AreEqual(3.8f, points[0].Position.y, .002f);
				Assert.AreEqual(-85f, points[0].Angle, .01f);
				Assert.AreEqual(3, points[0].Scale);
				Assert.AreEqual(-.447f, points[0].Normal.x, .002f);
				Assert.AreEqual(.447f, points.Attributes.Get<float>("exposure", 0), .002f);
				Assert.AreEqual(26.565f, points.Attributes.Get<float>("slope", 0), .05f);
				Assert.AreEqual(4f, points.Attributes.Get<float>("waterHeight", 0), .002f);
				Assert.AreEqual(-123, _node.Candidates[0].Position.y);
				Assert.IsNull(_node.Candidates.Attributes.GetColumn<int>("model"));
			});
		}

		[UnityTest]
		public IEnumerator WaterDistanceUsesWorldMetresOnBothAxes()
		{
			return UniTask.ToCoroutine(async () =>
			{
				var h = new float[65, 65];
				for (int z = 0; z <= 64; z++)
				{
					for (int x = 0; x <= 64; x++)
					{
						h[z, x] = .28125f;
					}
				}
				h[16, 16] = .2f;
				h[53, 32] = .2f;
				_terrain.SetHeights(0, 0, h);
				_node.MoistureDistance = 10;
				_node.MoistureHeight = 2;
				_node.Candidates = new PcgPointCloud();
				Site(51, 4);
				Site(64, 4);
				Site(48, 0);
				Site(69, 18.5f);
				_node.Rules[0] = new BiomeRule { Weight = 1, Moisture = new Vector2(.24f, .26f) };
				await _executor.ComputeAsync(CancellationToken.None);
				var result = _executor.Points.Value;
				Assert.AreEqual(2, result.Count);
				for (int i = 0; i < result.Count; i++)
				{
					Assert.AreEqual(.25f, result.Attributes.Get<float>("moisture", i), .001f);
				}
			});
		}

		[UnityTest]
		public IEnumerator TerrainLayerSelectsPaintedCellsWithoutChangingTheTerrain()
		{
			return UniTask.ToCoroutine(async () =>
			{
				var layer = new TerrainLayer();
				var soil = new TerrainLayer();
				try
				{
					_terrain.terrainLayers = new[] { layer, soil };
					var paint = new float[64, 64, 2];
					for (int z = 0; z < 64; z++)
					{
						for (int x = 0; x < 64; x++)
						{
							paint[z, x, z < 32 ? 0 : 1] = 1;
						}
					}
					_terrain.SetAlphamaps(0, 0, paint);
					_node.Candidates = new PcgPointCloud();
					Site(55, -1);
					Site(55, 11);
					Site(96, 24);
					_node.Rules[0] = new BiomeRule { Weight = 1, Layer = soil };
					await _executor.ComputeAsync(CancellationToken.None);
					var result = _executor.Points.Value;
					Assert.AreEqual(2, result.Count);
					Assert.Greater(result[0].Position.z, 8);
					Assert.Greater(result[1].Position.z, 8);
					Assert.AreSame(soil, _node.Rules[0].Layer);
					Assert.AreEqual(1, _terrain.GetAlphamaps(0, 0, 1, 1)[0, 0, 0]);
				}
				finally
				{
					_terrain.terrainLayers = System.Array.Empty<TerrainLayer>();
					Object.DestroyImmediate(layer);
					Object.DestroyImmediate(soil);
				}
			});
		}

		[UnityTest]
		public IEnumerator WaterBandsMatchTheNearestFloodedSampleOnALargeGrid()
		{
			return UniTask.ToCoroutine(async () =>
			{
				_terrain.heightmapResolution = 1025;
				_terrain.size = new Vector3(256, 32, 128);
				_node.Offset = new Vector3(0, -8, 0);
				var h = new float[1025, 1025];
				for (int z = 0; z <= 1024; z++)
				{
					for (int x = 0; x <= 1024; x++)
					{
						h[z, x] = .28125f;
					}
				}
				var sites = new[] { new int2(728, 851), new int2(82, 67), new int2(42, 501), new int2(528, 851), new int2(771, 166) };
				foreach (var p in sites)
				{
					h[p.y, p.x] = .2f;
				}
				_terrain.SetHeights(0, 0, h);
				_node.MoistureHeight = 2;
				_node.MoistureDistance = 128;
				_node.Candidates = new PcgPointCloud();
				for (int x = 0; x <= 256; x += 8)
				{
					for (int z = 0; z <= 128; z += 8)
					{
						Site(x, z);
					}
				}
				await _executor.ComputeAsync(CancellationToken.None);
				var output = _executor.Points.Value;
				Assert.AreEqual(_node.Candidates.Count, output.Count);
				for (int i = 0; i < output.Count; i++)
				{
					float nearest = 128;
					foreach (var q in sites)
					{
						float distance = math.distance(output[i].Position.xz, new float2(q.x * .25f, q.y * .125f));
						nearest = math.min(nearest, distance);
					}
					float expected = .5f * (1 - math.smoothstep(0, 128, nearest));
					Assert.AreEqual(expected, output.Attributes.Get<float>("moisture", i), .001f);
				}
			});
		}

		[UnityTest]
		public IEnumerator AnUnfloodedSlopeUsesHeightOnlyWhenDistanceIsDisabled()
		{
			return UniTask.ToCoroutine(async () =>
			{
				_node.WaterLevel = -9;
				_node.MoistureHeight = 2;
				_node.Candidates = new PcgPointCloud();
				Site(34, -5);
				await _executor.ComputeAsync(CancellationToken.None);
				Assert.AreEqual(0, _executor.Points.Value.Attributes.Get<float>("moisture", 0));
				_node.MoistureDistance = 0;
				await _executor.ComputeAsync(CancellationToken.None);
				Assert.AreEqual(.5, _executor.Points.Value.Attributes.Get<float>("moisture", 0), .0001);
			});
		}

		[UnityTest]
		public IEnumerator RepeatsAcrossWorkerBandsAndRespectsCompetitionAndCaps()
		{
			return UniTask.ToCoroutine(async () =>
			{
				_node.Rules.Clear();
				_node.Rules.Add(new BiomeRule { ModelId = 1, Weight = 1, Radius = 1.8f, MaxCount = 34, Grouping = .75f });
				_node.Rules.Add(new BiomeRule { ModelId = 2, Weight = 1, Radius = .5f, MaxCount = 92, Grouping = .9f });
				await _executor.ComputeAsync(CancellationToken.None);
				var cloud = _executor.Points.Value;
				Assert.AreEqual(126, cloud.Count);
				int first = cloud.GetContentHash();
				int trees = 0;
				int clumps = 0;
				for (int i = 0; i < cloud.Count; i++)
				{
					if (cloud.Attributes.Get<int>("model", i) == 1)
					{
						trees++;
					}
					for (int j = 0; j < i; j++)
					{
						float radius = _node.Rules[cloud.Attributes.Get<int>("model", i) - 1].Radius;
						radius += _node.Rules[cloud.Attributes.Get<int>("model", j) - 1].Radius;
						Assert.GreaterOrEqual(math.distance(cloud[i].Position.xz, cloud[j].Position.xz), radius - .0001f);
						if (cloud.Attributes.Get<int>("group", i) == cloud.Attributes.Get<int>("group", j))
						{
							clumps++;
						}
					}
				}
				Assert.AreEqual(34, trees);
				Assert.Greater(clumps, 50);
				await _executor.ComputeAsync(CancellationToken.None);
				Assert.AreEqual(first, _executor.Points.Value.GetContentHash());
				_node.Seed++;
				await _executor.ComputeAsync(CancellationToken.None);
				Assert.AreNotEqual(first, _executor.Points.Value.GetContentHash());
			});
		}

		[UnityTest]
		public IEnumerator EmptyMaskDoesNotFallBackToTheWholeTerrain()
		{
			return UniTask.ToCoroutine(async () =>
			{
				_node.Candidates = new PcgPointCloud();
				await _executor.ComputeAsync(CancellationToken.None);
				Assert.IsNotNull(_executor.Points.Value);
				Assert.AreEqual(0, _executor.PointsCount);
				_node.Candidates = null;
				_node.Surface = null;
				await _executor.ComputeAsync(CancellationToken.None);
				Assert.AreEqual(0, _executor.PointsCount);
			});
		}

		[UnityTest]
		public IEnumerator ComputingTheConnectedSurfaceKeepsTheVersion()
		{
			return UniTask.ToCoroutine(async () =>
			{
				var canvas = (TerrainCanvasNode)_graph.AddNode(typeof(TerrainCanvasNode), Vector2.zero);
				canvas.Terrain = _terrain;
				canvas.HeightResolution = 65;
				canvas.PaintResolution = 64;
				_node.Surface = null;
				var source = _graph.GetExecutor(canvas);
				Assert.IsTrue(_graph.Connect(source.GetOutputPort("Surface"), _executor.GetInputPort("Surface")));
				_graph.RecomputeAllVersions(true);
				int version = _executor.EffectiveVersion;
				await source.ComputeAsync(CancellationToken.None);
				await _executor.ComputeAsync(CancellationToken.None);
				_graph.RecomputeAllVersions(true);
				Assert.AreEqual(version, _executor.EffectiveVersion);
			});
		}

		[UnityTest]
		public IEnumerator BenchmarksValleyScaleWithTwelveRules()
		{
			return UniTask.ToCoroutine(async () =>
			{
				_terrain.heightmapResolution = 513;
				_terrain.size = new Vector3(256, 64, 256);
				_node.Offset = new Vector3(0, -16, 0);
				_node.Rules.Clear();
				for (int i = 0; i < 12; i++)
				{
					_node.Rules.Add(new BiomeRule { ModelId = i, Weight = .04f, Grouping = .8f, MaxCount = 128 });
				}
				await _executor.ComputeAsync(CancellationToken.None);
				var timer = Stopwatch.StartNew();
				await _executor.ComputeAsync(CancellationToken.None);
				timer.Stop();
				Assert.AreEqual(1536, _executor.PointsCount);
				TestContext.Out.WriteLine($"Biome Scatter, 513x513 heightmap, 65536 candidates, 12 rules: {timer.Elapsed.TotalMilliseconds:F2} ms.");
			});
		}

		private void Site(float x, float z, float density = 1)
		{
			_node.Candidates.Add(new PointData { Position = new float3(x, -123, z), Normal = math.up(), Scale = 2, Density = density });
		}
	}
}

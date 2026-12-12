using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using PCG.Exec;
using PCG.GraphModel;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace PCG.Terrain.Tests
{
	public sealed class TerrainTilesOutputTests
	{
		private readonly List<TerrainData> _sources = new();
		private readonly List<TerrainData> _outputs = new();
		private readonly List<TerrainStackSourceNodeExecutor> _readers = new();
		private readonly List<TerrainLayerNode> _layers = new();
		private readonly List<byte[]> _originals = new();
		private readonly List<string> _outputPaths = new();
		private TerrainTestAssets _assets;
		private TerrainLayer _soil;
		private TerrainLayer _path;
		private PcgExecGraph _graph;
		private TerrainTilesOutputNodeExecutor _writer;

		[SetUp]
		public void CreateInputs()
		{
			_assets = new TerrainTestAssets();
			_soil = new TerrainLayer();
			_path = new TerrainLayer();
			AssetDatabase.CreateAsset(_soil, _assets.Folder + "/Soil.terrainlayer");
			AssetDatabase.CreateAsset(_path, _assets.Folder + "/Path.terrainlayer");
			AssetDatabase.SaveAssetIfDirty(_soil);
			AssetDatabase.SaveAssetIfDirty(_path);
			_graph = new PcgExecGraph();
			_graph.Bind(new PcgGraphData(), "terrain-output-" + Path.GetFileName(_assets.Folder));
		}

		[TearDown]
		public void RemoveInputs()
		{
			foreach (var executor in _graph.Executors)
			{
				executor.ReleaseOutputs();
			}
			foreach (string path in _outputPaths)
			{
				foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(path))
				{
					Undo.ClearUndo(asset);
				}
			}
			_sources.Clear();
			_outputs.Clear();
			_outputPaths.Clear();
			_readers.Clear();
			_layers.Clear();
			_originals.Clear();
			_assets.Dispose();
		}

		[UnityTest]
		public IEnumerator AllChannelsApplyTogetherAndRestoreAfterUndoRedoAndRemoval()
		{
			return UniTask.ToCoroutine(async () =>
			{
				BuildPair();
				Assert.Throws<InvalidOperationException>(() => _writer.Apply());
				await Compute();
				Assert.AreEqual(2, _writer.Count.Value);
				CheckPair(false);
				Assert.AreEqual(2, _writer.Apply());
				CheckPair(true);
				int group = Undo.GetCurrentGroup();
				Assert.AreEqual(0, _writer.Apply());
				Assert.AreEqual(group, Undo.GetCurrentGroup());
				Undo.PerformUndo();
				CheckPair(false);
				Undo.PerformRedo();
				CheckPair(true);
				foreach (var layer in _layers)
				{
					layer.Enabled = false;
				}
				await Compute();
				Assert.AreEqual(2, _writer.Apply());
				CheckPair(false);
				Undo.PerformUndo();
				CheckPair(true);
				Undo.PerformRedo();
				CheckPair(false);
			});
		}

		[UnityTest]
		public IEnumerator LaterStageInheritsSourceOriginOutputAndChangedAreas()
		{
			return UniTask.ToCoroutine(async () =>
			{
				var center = new Vector3(-32, 67, 32);
				AddTile(-64, 0, center, false);
				var upstream = _readers[0];
				var paint = (SplatAroundPointsNode)_graph.AddNode(typeof(SplatAroundPointsNode), Vector2.zero);
				paint.Center = center;
				paint.Paint = _path;
				var hole = (HolesAroundPointsNode)_graph.AddNode(typeof(HolesAroundPointsNode), Vector2.zero);
				hole.Center = center;
				var stack = _graph.AddNode(typeof(TerrainStackSourceNode), Vector2.zero);
				var downstream = (TerrainStackSourceNodeExecutor)_graph.GetExecutor(stack);
				Assert.IsTrue(_graph.Connect(upstream.GetOutputPort("Tile"), downstream.GetInputPort("PreviousTile")));
				foreach (var layer in new TerrainLayerNode[] { paint, hole })
				{
					var executor = _graph.GetExecutor(layer);
					Assert.IsTrue(_graph.Connect(upstream.GetOutputPort("Tile"), executor.GetInputPort("PreviousTile")));
					Assert.IsTrue(_graph.Connect(executor.GetOutputPort("Layer"), downstream.GetInputPort("Layers")));
				}
				_readers[0] = downstream;
				ConnectTiles();
				await Compute();
				Assert.AreSame(_sources[0], downstream.Tile.Value.Source);
				Assert.AreSame(_outputs[0], downstream.Tile.Value.Output);
				Assert.AreEqual(new Vector3(-64, 17, 0), downstream.Tile.Value.Origin);
				Assert.AreEqual(1, _writer.Apply());
				Assert.AreEqual(.5f, Height(0, 32, 32), 1e-4f);
				Assert.IsTrue(_outputs[0].IsHole(32, 32));
				Assert.AreEqual(1f, _outputs[0].GetAlphamaps(32, 32, 1, 1)[0, 0, 1], 1e-3f);
				CheckSources();
				upstream.ReleaseOutputs();
				Assert.Throws<InvalidOperationException>(() => _writer.Apply());
			});
		}

		[UnityTest]
		public IEnumerator SavedTilesRetainTheMapsAcrossImportAndUndo()
		{
			return UniTask.ToCoroutine(async () =>
			{
				BuildPair();
				await Compute();
				Assert.AreEqual(2, _writer.Apply());
				for (int i = 0; i < _outputs.Count; i++)
				{
					AssetDatabase.SaveAssetIfDirty(_outputs[i]);
					AssetDatabase.ImportAsset(_outputPaths[i], ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
					_outputs[i] = AssetDatabase.LoadAssetAtPath<TerrainData>(_outputPaths[i]);
				}
				CheckPair(true);
				Undo.PerformUndo();
				CheckPair(false);
				Undo.PerformRedo();
				CheckPair(true);
			});
		}

		[UnityTest]
		public IEnumerator ExternalPaintChangeRejectsTheWholeBatch()
		{
			return UniTask.ToCoroutine(async () =>
			{
				BuildPair();
				await Compute();
				Assert.AreEqual(2, _writer.Apply());
				_outputs[1].SetAlphamaps(0, 32, new float[,,] { { { 1f, 0f } } });
				foreach (var layer in _layers)
				{
					layer.Enabled = false;
				}
				await Compute();
				Assert.Throws<InvalidOperationException>(() => _writer.Apply());
				Assert.AreEqual(1f, _outputs[1].GetAlphamaps(0, 32, 1, 1)[0, 0, 0], 1e-3f);
				Assert.AreEqual(1f, _outputs[0].GetAlphamaps(63, 32, 1, 1)[0, 0, 1], 1e-3f);
				Assert.IsTrue(_outputs[0].IsHole(63, 32));
				Assert.AreEqual(.5f, Height(0, 64, 32), 1e-4f);
				CheckSources();
			});
		}

		[UnityTest]
		public IEnumerator CancellationRestoresTheFirstWrittenTile()
		{
			return UniTask.ToCoroutine(async () =>
			{
				BuildPair();
				await Compute();
				Assert.Throws<OperationCanceledException>(() => _writer.Apply(new CancellationToken(true)));
				using var cancellation = new CancellationTokenSource();
				bool firstWritten = false;
				Assert.Throws<OperationCanceledException>(() => _writer.Apply(cancellation.Token, (step, total) =>
				{
					if (step == total - 1)
					{
						firstWritten = _outputs[0].IsHole(63, 32);
						cancellation.Cancel();
					}
				}));
				Assert.IsTrue(firstWritten);
				CheckPair(false);
				Assert.AreEqual(2, _writer.Apply());
				CheckPair(true);
			});
		}

		[UnityTest]
		public IEnumerator LastTileConflictStopsTheEntireBatch()
		{
			return UniTask.ToCoroutine(async () =>
			{
				BuildPair();
				_outputs[1].SetHoles(0, 32, new bool[,] { { false } });
				await Compute();
				int group = Undo.GetCurrentGroup();
				Assert.Throws<InvalidOperationException>(() => _writer.Apply());
				Assert.AreEqual(group, Undo.GetCurrentGroup());
				Assert.IsTrue(_outputs[1].IsHole(0, 32));
				Assert.IsFalse(_outputs[0].IsHole(63, 32));
				Assert.AreEqual(1, _outputs[0].alphamapLayers);
				Assert.AreEqual(0, Height(0, 64, 32));
				CheckSources();
			});
		}

		[UnityTest]
		public IEnumerator GridAndOutputOwnershipAreValidatedBeforeWriting()
		{
			return UniTask.ToCoroutine(async () =>
			{
				BuildPair();
				await Compute();
				var first = _readers[0].Tile.Value;
				Assert.Throws<ArgumentException>(() => PcgTerrainStackOps.ApplyTiles(new[] { first, first }));
				_readers[1].Data.TerrainOffset += Vector3.right;
				foreach (var layer in _layers.Where(layer => layer.Terrain == _sources[1]))
				{
					layer.Offset = _readers[1].Data.TerrainOffset;
				}
				await Compute();
				Assert.Throws<ArgumentException>(() => _writer.Apply());
				CheckPair(false);
				_readers[0].ReleaseOutputs();
				Assert.Throws<InvalidOperationException>(() => _writer.Apply());
			});
		}

		[UnityTest]
		public IEnumerator SharedEdgeDetectsOutsideEditsFarFromTheLayer()
		{
			return UniTask.ToCoroutine(async () =>
			{
				BuildPair();
				await Compute();
				_outputs[1].SetHeights(0, 2, new float[,] { { .25f } });
				Assert.Throws<InvalidOperationException>(() => _writer.Apply());
				Assert.AreEqual(.25f, Height(1, 0, 2), 1e-4f);
				Assert.AreEqual(0, Height(0, 64, 32));
				Assert.AreEqual(1, _outputs[0].alphamapLayers);
				Assert.IsFalse(_outputs[0].IsHole(63, 32));
				CheckSources();
			});
		}

		[UnityTest]
		public IEnumerator FourTilesShareAnEditedCornerRegardlessOfInputOrder()
		{
			return UniTask.ToCoroutine(async () =>
			{
				AddTile(0, 0, new Vector3(0, 92, 0), false);
				AddTile(-64, 0, null, false);
				AddTile(0, -64, null, false);
				AddTile(-64, -64, new Vector3(0, 42, 0), false);
				ConnectTiles();
				await Compute();
				Assert.AreEqual(4, _writer.Apply());
				Assert.AreEqual(.25f, Height(0, 0, 0), 1e-4f);
				Assert.AreEqual(Height(0, 0, 0), Height(1, 64, 0));
				Assert.AreEqual(Height(0, 0, 0), Height(2, 0, 64));
				Assert.AreEqual(Height(0, 0, 0), Height(3, 64, 64));
				foreach (var path in _outputPaths)
				{
					var stack = AssetDatabase.LoadAllAssetsAtPath(path).OfType<PcgTerrainHeightStackAsset>().Single();
					Assert.Less(stack.Bounds.width, 16);
					Assert.Less(stack.Bounds.height, 16);
				}
				Assert.AreEqual(0, PcgTerrainStackOps.ApplyTiles(_readers.Select(reader => reader.Tile.Value).Reverse().ToArray()));
				Undo.PerformUndo();
				Assert.AreEqual(0, Height(0, 0, 0));
				Assert.AreEqual(0, Height(3, 64, 64));
				CheckSources();
			});
		}

		private void BuildPair()
		{
			var center = new Vector3(0, 67, 32);
			AddTile(-64, 0, center, true);
			AddTile(0, 0, center, true);
			ConnectTiles();
		}

		private void AddTile(float x, float z, Vector3? center, bool maps)
		{
			int index = _sources.Count;
			var origin = new Vector3(x, 17, z);
			var terrain = new TerrainData { heightmapResolution = 65, alphamapResolution = 64, size = new Vector3(64, 100, 64) };
			string file = _assets.Folder + "/Base" + index + ".asset";
			AssetDatabase.CreateAsset(terrain, file);
			terrain.terrainLayers = new[] { _soil };
			var alpha = new float[64, 64, 1];
			for (int row = 0; row < 64; row++)
			{
				for (int column = 0; column < 64; column++)
				{
					alpha[row, column, 0] = 1;
				}
			}
			terrain.SetAlphamaps(0, 0, alpha);
			EditorUtility.SetDirty(terrain);
			AssetDatabase.SaveAssetIfDirty(terrain);
			_sources.Add(terrain);
			_originals.Add(File.ReadAllBytes(file));
			string outputPath = _assets.Folder + "/Output" + index + ".asset";
			_outputPaths.Add(outputPath);
			var output = PcgTerrainHeightOutput.Create(terrain, outputPath);
			_outputs.Add(output);
			if (center.HasValue)
			{
				AddLayer<FlattenAroundPointsNode>().Center = center.Value;
				if (maps)
				{
					var paint = AddLayer<SplatAroundPointsNode>();
					paint.Center = center.Value;
					paint.Paint = _path;
					AddLayer<HolesAroundPointsNode>().Center = center.Value;
				}
			}

			var stack = (TerrainStackSourceNode)_graph.AddNode(typeof(TerrainStackSourceNode), Vector2.zero);
			stack.Terrain = terrain;
			stack.TerrainOffset = origin;
			stack.HeightOutput = output;
			var reader = (TerrainStackSourceNodeExecutor)_graph.GetExecutor(stack);
			_readers.Add(reader);
			foreach (var layer in _layers.Where(layer => layer.Terrain == terrain))
			{
				Assert.IsTrue(_graph.Connect(_graph.GetExecutor(layer).GetOutputPort("Layer"), reader.GetInputPort("Layers")));
			}

			T AddLayer<T>() where T : TerrainLayerNode
			{
				var node = (T)_graph.AddNode(typeof(T), Vector2.zero);
				node.Terrain = terrain;
				node.Offset = origin;
				_layers.Add(node);
				return node;
			}
		}

		private void ConnectTiles()
		{
			var node = _graph.AddNode(typeof(TerrainTilesOutputNode), Vector2.zero);
			_writer = (TerrainTilesOutputNodeExecutor)_graph.GetExecutor(node);
			foreach (var reader in _readers)
			{
				Assert.IsTrue(_graph.Connect(reader.GetOutputPort("Tile"), _writer.GetInputPort("Tiles")));
			}
		}

		private async UniTask Compute()
		{
			foreach (var node in _graph.Data.Nodes)
			{
				await _graph.GetExecutor(node).ComputeAsync(CancellationToken.None);
			}
		}

		private float Height(int index, int x, int z)
		{
			return _outputs[index].GetHeights(x, z, 1, 1)[0, 0];
		}

		private void CheckPair(bool applied)
		{
			Assert.AreEqual(Height(0, 64, 32), Height(1, 0, 32));
			Assert.AreEqual(applied ? .5f : 0f, Height(0, 64, 32), 1e-4f);
			for (int i = 0; i < _outputs.Count; i++)
			{
				int x = i == 0 ? 63 : 0;
				var output = _outputs[i];
				Assert.AreEqual(applied, output.IsHole(x, 32));
				Assert.AreEqual(applied ? 2 : 1, output.alphamapLayers);
				Assert.AreSame(_soil, output.terrainLayers[0]);
				if (applied)
				{
					Assert.AreSame(_path, output.terrainLayers[1]);
				}
				Assert.AreEqual(1f, output.GetAlphamaps(x, 32, 1, 1)[0, 0, applied ? 1 : 0], 1e-3f);
			}
			CheckSources();
		}

		private void CheckSources()
		{
			for (int i = 0; i < _sources.Count; i++)
			{
				var source = _sources[i];
				Assert.IsFalse(EditorUtility.IsDirty(source));
				Assert.AreEqual(1, source.alphamapLayers);
				Assert.IsFalse(source.IsHole(0, 32));
				Assert.IsFalse(source.IsHole(63, 32));
				Assert.AreEqual(0, source.GetHeights(0, 0, 1, 1)[0, 0]);
				CollectionAssert.AreEqual(_originals[i], File.ReadAllBytes(AssetDatabase.GetAssetPath(source)));
			}
		}
	}
}

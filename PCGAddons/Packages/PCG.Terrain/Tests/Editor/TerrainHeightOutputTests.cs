using System;
using System.Collections;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using PCG.Exec;
using PCG.GraphModel;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace PCG.Terrain.Tests
{
	public sealed class TerrainHeightOutputTests
	{
		private TerrainTestAssets _assets;
		private TerrainData _source;
		private TerrainData _output;
		private TerrainData _preview;
		private string _sourcePath;
		private string _outputPath;

		private PcgTerrainHeightStackAsset Stack => AssetDatabase.LoadAllAssetsAtPath(_outputPath)
			.OfType<PcgTerrainHeightStackAsset>().Single();

		[SetUp]
		public void SetUp()
		{
			_assets = new TerrainTestAssets();
			_sourcePath = AssetDatabase.GenerateUniqueAssetPath(_assets.Folder + "/PCGHeightTestSource.asset");
			_outputPath = AssetDatabase.GenerateUniqueAssetPath(_assets.Folder + "/PCGHeightTestOutput.asset");
			_source = new TerrainData { heightmapResolution = 257, alphamapResolution = 64, size = new Vector3(256, 100, 256) };
			_source.SetHeights(254, 3, new float[,] { { 0.25f } });
			AssetDatabase.CreateAsset(_source, _sourcePath);
			AssetDatabase.SaveAssetIfDirty(_source);
			_output = PcgTerrainHeightOutput.Create(_source, _outputPath);
			_preview = Object.Instantiate(_source);
		}

		[TearDown]
		public void TearDown()
		{
			if (_preview != null)
			{
				Object.DestroyImmediate(_preview);
			}
			foreach (string path in new[] { _outputPath, _sourcePath })
			{
				if (!string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(path, AssetPathToGUIDOptions.OnlyExistingAssets)))
				{
					foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(path))
					{
						Undo.ClearUndo(asset);
					}
					AssetDatabase.DeleteAsset(path);
				}
			}
			_assets.Dispose();
		}

		[Test]
		public void ApplyWritesMinimalRectangleAndNoOpDoesNotRecordUndo()
		{
			var bounds = new RectInt(250, 0, 7, 8);
			_preview.SetHeights(255, 4, new float[,] { { 0.5f, 1 } });
			_preview.SetHeights(249, 4, new float[,] { { 1 } });
			Assert.AreEqual(new RectInt(255, 4, 2, 1), Apply(bounds));
			Assert.AreEqual(1, Stack.Revision);
			CollectionAssert.AreEqual(new[] { 1, 1, 0, 0 }, Stack.Chunks.Select(c => c.Revision));
			AssertHeight(249, 4, 0);
			AssertHeight(254, 3, 0.25f);
			AssertHeight(255, 4, 0.5f);
			AssertHeight(256, 4, 1);
			Assert.AreEqual(0, _source.GetHeights(255, 4, 1, 1)[0, 0]);
			AssetDatabase.SaveAssetIfDirty(_output);
			int group = Undo.GetCurrentGroup();
			Assert.AreEqual(default(RectInt), Apply(bounds));
			Assert.IsFalse(EditorUtility.IsDirty(_output));
			Assert.AreEqual(group, Undo.GetCurrentGroup());
			Assert.AreEqual(1, Stack.Revision);
			Undo.PerformUndo();
			AssertHeight(255, 4, 0);
			AssertHeight(256, 4, 0);
			Undo.PerformRedo();
			AssertHeight(255, 4, 0.5f);
			AssertHeight(256, 4, 1);
		}

		[Test]
		public void MovedAndRemovedLayersRestoreSourceAndUndoAfterReimport()
		{
			_preview.SetHeights(254, 3, new float[,] { { 0.75f } });
			_preview.SetHeights(256, 6, new float[,] { { 0.5f } });
			Apply(new RectInt(254, 3, 1, 1));
			Reload();
			AssertHeight(254, 3, 0.75f);
			Assert.AreEqual(new RectInt(254, 3, 3, 4), Apply(new RectInt(256, 6, 1, 1)));
			AssertHeight(254, 3, 0.25f);
			AssertHeight(256, 6, 0.5f);
			Reload();
			Assert.AreEqual(new RectInt(256, 6, 1, 1), Apply(default));
			AssertHeight(256, 6, 0);
			Reload();
			Undo.PerformUndo();
			AssertHeight(256, 6, 0.5f);
			Assert.AreEqual(2, Stack.Revision);
			Undo.PerformUndo();
			AssertHeight(254, 3, 0.75f);
			AssertHeight(256, 6, 0);
			Assert.AreEqual(1, Stack.Revision);
			Reload();
			Undo.PerformRedo();
			AssertHeight(254, 3, 0.25f);
			AssertHeight(256, 6, 0.5f);
			Undo.PerformRedo();
			AssertHeight(256, 6, 0);
			Reload();
			Assert.AreEqual(3, Stack.Revision);
			Assert.AreEqual(Stack.Revision, Stack.Stamp.Revision);
			Assert.AreEqual(default(RectInt), Apply(default));
		}

		[Test]
		public void InvalidTargetsAndOutOfRangeRequestsCannotWrite()
		{
			string otherPath = AssetDatabase.GenerateUniqueAssetPath(_assets.Folder + "/PCGHeightTestOther.asset");
			try
			{
				Assert.IsTrue(AssetDatabase.CopyAsset(_sourcePath, otherPath));
				var other = AssetDatabase.LoadAssetAtPath<TerrainData>(otherPath);
				var bounds = new RectInt(0, 0, 1, 1);
				_preview.SetHeights(0, 0, new float[,] { { 1 } });
				Assert.Throws<ArgumentException>(() => PcgTerrainHeightOutput.Create(_source, otherPath));
				Assert.Throws<ArgumentException>(() => PcgTerrainStackOps.ApplyHeights(_source, other, _preview, bounds));
				Assert.Throws<ArgumentException>(() => PcgTerrainStackOps.ApplyHeights(_source, _source, _preview, bounds));
				Assert.Throws<ArgumentException>(() => PcgTerrainStackOps.ApplyHeights(other, _output, _preview, bounds));
				Assert.Throws<ArgumentException>(() => PcgTerrainStackOps.ApplyHeights(_source, _output, other, bounds));
				Assert.Throws<ArgumentOutOfRangeException>(() => Apply(new RectInt(256, 0, 2, 1)));
				Assert.Throws<ArgumentOutOfRangeException>(() => Apply(new RectInt(-1, 0, 1, 1)));
				_preview.size += Vector3.up;
				Assert.Throws<ArgumentException>(() => Apply(bounds));
				Assert.AreEqual(0, _source.GetHeights(0, 0, 1, 1)[0, 0]);
				Assert.AreEqual(0, other.GetHeights(0, 0, 1, 1)[0, 0]);
				Assert.AreEqual(0, Stack.Revision);
				AssertHeight(0, 0, 0);
			}
			finally
			{
				AssetDatabase.DeleteAsset(otherPath);
			}
		}

		[Test]
		public void SameRequestChecksPreviewAndOutputAfterUpdates()
		{
			var bounds = new RectInt(253, 2, 4, 3);
			_preview.SetHeights(253, 3, new float[,] { { 1f } });
			Apply(bounds);
			Assert.AreEqual(default(RectInt), Apply(bounds));
			_preview.SetHeightsDelayLOD(253, 3, new float[,] { { 0.5f } });
			_preview.SyncHeightmap();
			Assert.AreEqual(new RectInt(253, 3, 1, 1), Apply(bounds));
			AssertHeight(253, 3, 0.5f);
			_output.SetHeights(254, 3, new float[,] { { 0.75f } });
			Assert.Throws<InvalidOperationException>(() => Apply(bounds));
			AssertHeight(254, 3, 0.75f);
			Assert.AreEqual(2, Stack.Revision);
		}

		[Test]
		public void DuplicateDoesNotInheritOwnership()
		{
			string copyPath = AssetDatabase.GenerateUniqueAssetPath(_assets.Folder + "/PCGHeightTestDuplicate.asset");
			Assert.IsTrue(AssetDatabase.CopyAsset(_outputPath, copyPath));
			try
			{
				var copy = AssetDatabase.LoadAssetAtPath<TerrainData>(copyPath);
				_preview.SetHeights(5, 3, new float[,] { { 1 } });
				Assert.Throws<ArgumentException>(() =>
					PcgTerrainStackOps.ApplyHeights(_source, copy, _preview, new RectInt(5, 3, 1, 1)));
				Assert.AreEqual(0, copy.GetHeights(5, 3, 1, 1)[0, 0]);
				AssertHeight(5, 3, 0);
			}
			finally
			{
				AssetDatabase.DeleteAsset(copyPath);
			}
		}

		[Test]
		public void RejectAffectedExternalChangesBeforeAnyChunkWrite()
		{
			_preview.SetHeights(255, 5, new float[,] { { 1, 1 } });
			_output.SetHeights(256, 5, new float[,] { { 0.5f } });
			Assert.Throws<InvalidOperationException>(() => Apply(new RectInt(255, 5, 2, 1)));
			Assert.AreEqual(0, Stack.Revision);
			AssertHeight(255, 5, 0);
			AssertHeight(256, 5, 0.5f);
			_source.SetHeights(2, 8, new float[,] { { 0.5f } });
			EditorUtility.SetDirty(_source);
			Assert.Throws<ArgumentException>(() => Apply(new RectInt(255, 5, 1, 1)));
			AssetDatabase.SaveAssetIfDirty(_source);
			Assert.Throws<ArgumentException>(() => Apply(new RectInt(255, 5, 1, 1)));
			AssertHeight(255, 5, 0);
		}

		[UnityTest]
		public IEnumerator GraphOnlyWritesOnExplicitApply()
		{
			return UniTask.ToCoroutine(async () =>
			{
				var graph = new PcgExecGraph();
				graph.Bind(new PcgGraphData(), "terrain-height-output");
				try
				{
					var layer = (FlattenAroundPointsNode)graph.AddNode(typeof(FlattenAroundPointsNode), Vector2.zero);
					layer.Terrain = _source;
					layer.Center = new Vector3(32, 50, 32);
					var reader = (TerrainStackSourceNode)graph.AddNode(typeof(TerrainStackSourceNode), Vector2.zero);
					reader.Terrain = _source;
					reader.HeightOutput = _output;
					var executor = (TerrainStackSourceNodeExecutor)graph.GetExecutor(reader);
					Assert.Throws<InvalidOperationException>(() => executor.ApplyHeights());
					Assert.IsTrue(graph.Connect(graph.GetExecutor(layer).GetOutputPort("Layer"), executor.GetInputPort("Layers")));
					foreach (var node in graph.Data.Nodes)
					{
						await graph.GetExecutor(node).ComputeAsync(CancellationToken.None);
					}
					AssertHeight(32, 32, 0);
					Assert.IsTrue(executor.ApplyHeights().Contains(new Vector2Int(32, 32)));
					AssertHeight(32, 32, 0.5f);
					Assert.AreEqual(default(RectInt), executor.ApplyHeights());
					Assert.AreEqual(0, _source.GetHeights(32, 32, 1, 1)[0, 0]);
					executor.Surface.Value.SetHeights(32, 32, new float[,] { { 1 } });
					Assert.Throws<InvalidOperationException>(() => executor.ApplyHeights());
					AssertHeight(32, 32, 0.5f);
					executor.ReleaseOutputs();
					Assert.Throws<InvalidOperationException>(() => executor.ApplyHeights());
				}
				finally
				{
					foreach (var executor in graph.Executors)
					{
						executor.ReleaseOutputs();
					}
				}
			});
		}

		private RectInt Apply(RectInt bounds)
		{
			return PcgTerrainStackOps.ApplyHeights(_source, _output, _preview, bounds);
		}

		private void Reload()
		{
			AssetDatabase.SaveAssetIfDirty(_output);
			AssetDatabase.ImportAsset(_outputPath, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
			_output = AssetDatabase.LoadAssetAtPath<TerrainData>(_outputPath);
		}

		private void AssertHeight(int x, int z, float expected)
		{
			Assert.AreEqual(expected, _output.GetHeights(x, z, 1, 1)[0, 0], 1e-4f, $"({x}, {z})");
		}
	}
}

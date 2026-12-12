using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace PCG.Terrain
{
	public static class PcgTerrainHeightOutput
	{
		private const string Menu = "Assets/Create/PCG/Terrain Height Output";

		[MenuItem(Menu, true)]
		private static bool CanCreate()
		{
			return Selection.activeObject is TerrainData source && AssetDatabase.IsMainAsset(source);
		}

		[MenuItem(Menu)]
		private static void CreateSelected()
		{
			var source = (TerrainData)Selection.activeObject;
			string path = AssetDatabase.GetAssetPath(source);
			string output = AssetDatabase.GenerateUniqueAssetPath(Path.ChangeExtension(path, null) + " PCG.asset");
			try
			{
				EditorGUIUtility.PingObject(Create(source, output));
			}
			catch (ArgumentException error)
			{
				Debug.LogError(error.Message, source);
			}
		}

		public static TerrainData Create(TerrainData source, string path)
		{
			CheckEditor();
			string sourcePath = GetSourcePath(source);
			if (AssetDatabase.LoadAllAssetsAtPath(sourcePath).OfType<PcgTerrainHeightStackAsset>().Any())
			{
				throw new ArgumentException("Use a source terrain instead of a PCG output.");
			}
			if (string.IsNullOrEmpty(path) || !path.StartsWith("Assets/", StringComparison.Ordinal)
				|| !path.EndsWith(".asset", StringComparison.OrdinalIgnoreCase) || path.Contains('\\')
				|| path.Split('/').Any(part => part.Length == 0 || part == "." || part == "..")
				|| !AssetDatabase.IsValidFolder(path.Substring(0, path.LastIndexOf('/')))
				|| File.Exists(path) || File.Exists(path + ".meta")
				|| !string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(path, AssetPathToGUIDOptions.OnlyExistingAssets)))
			{
				throw new ArgumentException("Specify a new .asset file in an existing Assets folder.");
			}
			if (!AssetDatabase.CopyAsset(sourcePath, path))
			{
				throw new InvalidOperationException("Cannot copy the source terrain.");
			}
			try
			{
				var output = AssetDatabase.LoadAssetAtPath<TerrainData>(path);
				var stack = Attach<PcgTerrainHeightStackAsset>(output, "PCG Height Stack");
				stack.Source = source;
				stack.Output = output;
				stack.OutputGuid = AssetDatabase.AssetPathToGUID(path);
				stack.SourceHash = AssetDatabase.GetAssetDependencyHash(sourcePath).ToString();
				stack.Resolution = output.heightmapResolution;
				stack.Size = output.size;
				stack.Chunks = new PcgTerrainHeightChunk[stack.Columns * stack.Columns];
				stack.Stamp = Attach<PcgTerrainHeightStamp>(output, "PCG Height Stamp");
				stack.Stamp.ChunkRevisions = new int[stack.Chunks.Length];
				PcgTerrainMaps.Capture(stack);
				for (int i = 0; i < stack.Chunks.Length; i++)
				{
					var bounds = stack.ChunkBounds(i);
					var chunk = Attach<PcgTerrainHeightChunk>(output, $"PCG Heights {i}");
					chunk.Index = i;
					chunk.Levels = new ushort[bounds.width * bounds.height];
					var heights = output.GetHeights(bounds.x, bounds.y, bounds.width, bounds.height);
					for (int z = 0, pixel = 0; z < bounds.height; z++)
					{
						for (int x = 0; x < bounds.width; x++)
						{
							chunk.Levels[pixel++] = PcgTerrainMath.EncodeHeight(heights[z, x], 0, 1);
						}
					}
					stack.Chunks[i] = chunk;
				}
				EditorUtility.SetDirty(output);
				AssetDatabase.SaveAssetIfDirty(output);
				AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
				output = AssetDatabase.LoadAssetAtPath<TerrainData>(path);
				Require(source, output);
				return output;
			}
			catch
			{
				AssetDatabase.DeleteAsset(path);
				throw;
			}
		}

		internal static T Attach<T>(TerrainData output, string name) where T : ScriptableObject
		{
			var asset = ScriptableObject.CreateInstance<T>();
			asset.name = name;
			asset.hideFlags = HideFlags.HideInHierarchy | HideFlags.NotEditable;
			AssetDatabase.AddObjectToAsset(asset, output);
			EditorUtility.SetDirty(asset);
			return asset;
		}

		internal static void CheckEditor()
		{
			if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
			{
				throw new InvalidOperationException("Wait for Edit Mode and script compilation to finish.");
			}
		}

		private static string GetSourcePath(TerrainData source)
		{
			if (source == null || !AssetDatabase.IsMainAsset(source) || EditorUtility.IsDirty(source))
			{
				throw new ArgumentException("Save the source terrain as a separate asset first.");
			}
			return AssetDatabase.GetAssetPath(source);
		}

		internal static PcgTerrainHeightStackAsset Require(TerrainData source, TerrainData output)
		{
			string sourcePath = GetSourcePath(source);
			if (output == null || source == output || !AssetDatabase.IsMainAsset(output))
			{
				throw new ArgumentException("Use a separate PCG Terrain Height Output.");
			}
			string path = AssetDatabase.GetAssetPath(output);
			var stacks = AssetDatabase.LoadAllAssetsAtPath(path).OfType<PcgTerrainHeightStackAsset>().ToArray();
			if (stacks.Length != 1 || stacks[0].Source != source || stacks[0].Output != output)
			{
				throw new ArgumentException("Create a PCG Terrain Height Output from this source.");
			}
			var stack = stacks[0];
			Validate(stack);
			if (stack.SourceHash != AssetDatabase.GetAssetDependencyHash(sourcePath).ToString()
				|| stack.Resolution != source.heightmapResolution || !stack.Size.Equals(source.size))
			{
				throw new ArgumentException("The source has changed. Create a new PCG Terrain Height Output.");
			}
			return stack;
		}

		internal static void Validate(PcgTerrainHeightStackAsset stack)
		{
			var output = stack.Output;
			string path = AssetDatabase.GetAssetPath(stack);
			if (output == null || output == stack.Source || !AssetDatabase.IsMainAsset(output)
				|| !path.StartsWith("Assets/", StringComparison.Ordinal) || AssetDatabase.GetAssetPath(output) != path
				|| stack.OutputGuid != AssetDatabase.AssetPathToGUID(path) || !AssetDatabase.IsOpenForEdit(output)
				|| stack.Resolution != output.heightmapResolution || !stack.Size.Equals(output.size)
				|| stack.Stamp == null || AssetDatabase.GetAssetPath(stack.Stamp) != path
				|| stack.Chunks == null || stack.Chunks.Length != stack.Columns * stack.Columns
				|| stack.Stamp.ChunkRevisions == null || stack.Stamp.ChunkRevisions.Length != stack.Chunks.Length)
			{
				throw new ArgumentException("The PCG height output is read-only, damaged or has a different grid.");
			}
			for (int i = 0; i < stack.Chunks.Length; i++)
			{
				var chunk = stack.Chunks[i];
				var bounds = stack.ChunkBounds(i);
				if (chunk == null || chunk.Index != i || AssetDatabase.GetAssetPath(chunk) != path
					|| chunk.Levels == null || chunk.Levels.Length != bounds.width * bounds.height)
				{
					throw new ArgumentException($"Invalid PCG height chunk {i}.");
				}
			}
		}
	}
}

using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using UnityTerrain = UnityEngine.Terrain;

namespace PCG.Terrain.Spike
{
	public sealed class TerrainSpikeStand : IDisposable
	{
		public readonly List<UnityTerrain> Terrains = new();
		private readonly List<Object> _owned = new();
		private readonly List<string> _assets = new();
		private readonly Scene _previous = SceneManager.GetActiveScene();
		private readonly Object[] _selection = Selection.objects;
		private readonly Scene _scene;
		private readonly int _grouping;

		public TerrainSpikeStand()
		{
			if (EditorApplication.isPlayingOrWillChangePlaymode)
			{
				throw new InvalidOperationException("Run the terrain spike in Edit Mode.");
			}
			_grouping = int.MaxValue;
			while (UnityTerrain.activeTerrains.Any(t => t.groupingID == _grouping))
			{
				_grouping--;
			}
			_scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
			SceneManager.SetActiveScene(_scene);
			Undo.IncrementCurrentGroup();
		}

		public UnityTerrain Create(int resolution, Vector3 size, Vector3 position, bool stored = false)
		{
			var data = Own(new TerrainData());
			if (stored)
			{
				AssetDatabase.CreateAsset(data, NewAssetPath());
			}
			data.heightmapResolution = resolution;
			data.size = size;
			var go = UnityTerrain.CreateTerrainGameObject(data);
			go.name = $"Spike {Terrains.Count}";
			data.name = go.name + " Data";
			go.transform.position = position;
			var terrain = go.GetComponent<UnityTerrain>();
			terrain.allowAutoConnect = false;
			terrain.groupingID = _grouping;
			Terrains.Add(terrain);
			return terrain;
		}

		public UnityTerrain CreateWithAlphamaps(int resolution, int alphamapResolution, int layers, bool stored = false)
		{
			var terrain = Create(resolution, new Vector3(resolution - 1, 600, resolution - 1), Vector3.zero, stored);
			terrain.terrainData.alphamapResolution = alphamapResolution;
			terrain.terrainData.terrainLayers = Layers(layers);
			return terrain;
		}

		public TerrainLayer[] Layers(int count)
		{
			var result = new TerrainLayer[count];
			for (int i = 0; i < count; i++)
			{
				result[i] = Own(new TerrainLayer { diffuseTexture = White(), name = $"Layer {i}" });
			}
			return result;
		}

		private Texture2D White()
		{
			var texture = Own(new Texture2D(4, 4));
			texture.SetPixels(Enumerable.Repeat(Color.white, 16).ToArray());
			texture.Apply();
			return texture;
		}

		public void PrepareVegetation(TerrainData data, int resolution)
		{
			data.SetDetailResolution(resolution, 16);
			data.detailPrototypes = new[]
			{
				new DetailPrototype { prototypeTexture = White(), renderMode = DetailRenderMode.GrassBillboard }
			};
			var root = new GameObject("Terrain Spike Prototype", typeof(MeshFilter), typeof(MeshRenderer));
			try
			{
				root.GetComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
				root.GetComponent<MeshRenderer>().sharedMaterial = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Material.mat");
				var prefab = PrefabUtility.SaveAsPrefabAsset(root, NewAssetPath("prefab"));
				data.treePrototypes = new[] { new TreePrototype { prefab = prefab } };
			}
			finally
			{
				Object.DestroyImmediate(root);
			}
		}

		public static TreeInstance[] Trees(int count)
		{
			var random = new System.Random(1);
			var result = new TreeInstance[count];
			for (int i = 0; i < count; i++)
			{
				result[i] = new TreeInstance
				{
					position = new Vector3((float)random.NextDouble(), 0, (float)random.NextDouble()),
					widthScale = 1, heightScale = 1, color = Color.white, lightmapColor = Color.white
				};
			}
			return result;
		}

		public string NewAssetPath(string extension = "asset")
		{
			var path = AssetDatabase.GenerateUniqueAssetPath($"Assets/Spike/TerrainStackSpike/Temp_{Guid.NewGuid():N}.{extension}");
			_assets.Add(path);
			return path;
		}

		public T Own<T>(T value) where T : Object
		{
			_owned.Add(value);
			return value;
		}

		public void Dispose()
		{
			Undo.IncrementCurrentGroup();
			foreach (var item in _owned)
			{
				if (item)
				{
					Undo.ClearUndo(item);
				}
			}
			SceneManager.SetActiveScene(_previous);
			EditorSceneManager.CloseScene(_scene, true);
			Selection.objects = _selection;
			foreach (var item in _owned)
			{
				if (item && !EditorUtility.IsPersistent(item))
				{
					Object.DestroyImmediate(item);
				}
			}
			foreach (var path in _assets)
			{
				AssetDatabase.DeleteAsset(path);
			}
		}
	}
}

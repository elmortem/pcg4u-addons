using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using PCG.Exec;
using PCG.GraphModel;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace PCG.Geometry.Examples
{
	[CreateAssetMenu(menuName = "PCG/Landscape Example")]
	public sealed class LandscapeExample : ScriptableObject
	{
		public GameObject Lighting;
		public PcgSubGraph Layout;
		public List<PcgSubGraph> Models = new();
		public int Layer;
		private static bool _busy;

		[MenuItem("Assets/PCG/Generate Landscape", true)]
		private static bool CanGenerate()
		{
			return Selection.activeObject is LandscapeExample && !_busy && !EditorApplication.isPlayingOrWillChangePlaymode;
		}

		[MenuItem("Assets/PCG/Generate Landscape")]
		private static async void Generate()
		{
			var recipe = (LandscapeExample)Selection.activeObject;
			try
			{
				_busy = true;
				string path = AssetDatabase.GenerateUniqueAssetPath("Assets/" + recipe.name + " Generated");
				var scene = await recipe.BuildAsync(path, CancellationToken.None);
				Debug.Log($"Generated {scene.path}");
			}
			catch (OperationCanceledException)
			{
				Debug.Log("Landscape generation canceled.");
			}
			catch (Exception error)
			{
				Debug.LogException(error);
			}
			finally
			{
				_busy = false;
				EditorUtility.ClearProgressBar();
			}
		}

		public async Task<Scene> BuildAsync(string folder, CancellationToken ct)
		{
			if (folder != null && (Path.GetDirectoryName(folder) != "Assets" || Path.GetFileName(folder) is "." or ".."
				|| Directory.Exists(folder) || File.Exists(folder)))
			{
				throw new ArgumentException("Use a new folder immediately below Assets.");
			}
			var objects = new List<(int id, Vector3 pos, float yaw, float scale)>();
			var resources = new Dictionary<PcgSubGraph, (Mesh mesh, Material[] materials)>();
			var scene = default(Scene);
			bool done = false;
			try
			{
				for (int i = -1; i < Models.Count; i++)
				{
					var source = i < 0 ? Layout : Models[i];
					if (!source)
					{
						throw new InvalidOperationException($"Missing graph at index {i}.");
					}
					if (resources.ContainsKey(source))
					{
						continue;
					}
					Check(source.name, (i + 1f) / (Models.Count + 1) * .66f);
					var asset = Instantiate(source);
					var graph = new PcgExecGraph { Host = asset };
					try
					{
						var data = asset.GraphData;
						int count = data.Edges.Count;
						graph.Bind(data, AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(source)), new PcgNodeAddress(), PcgExecGraphBindOptions.Authoring);
						if (data.Edges.Count != count)
						{
							throw new InvalidOperationException($"Check the connections on {source.name}.");
						}
						if (i == -1)
						{
							var sites = (SurfaceScatterNodeExecutor)graph.GetExecutor(data.Nodes.OfType<SurfaceScatterNode>().Single().NodeId);
							await PcgComputeSystem.ResolveAsync(sites, ct).AsTask();
							var points = sites.Results.Value;
							for (int row = 0; row < points.Count; row++)
							{
								var point = points[row];
								int id = points.Attributes.Get<int>("model", row);
								if ((uint)id >= Models.Count)
								{
									throw new ArgumentException($"Missing model {id} for row {row}.");
								}
								objects.Add((id, point.Position, points.Attributes.Get<float>("yaw", row), point.Scale));
							}
							if (!Models.Contains(source))
							{
								continue;
							}
						}
						var sink = data.Nodes.OfType<GeometryOutputNode>().Single();
						if (!sink.DataOnly)
						{
							throw new InvalidOperationException($"Enable Data Only on {source.name}.");
						}
						var output = (GeometryOutputNodeExecutor)graph.GetExecutor(sink.NodeId);
						await PcgComputeSystem.ResolveAsync(output, ct).AsTask();
						var parts = output.Results.Value;
						if (parts.Count == 0 || parts.Any(p => !ReferenceEquals(p.Vertices, parts[0].Vertices)))
						{
							throw new InvalidOperationException($"Merge the geometry before Geometry Output on {source.name}.");
						}
						var entries = new List<(Material material, int[] indices)>();
						foreach (var part in parts)
						{
							if (part.GetType().GetField("Sections")?.GetValue(part) is Array sections && sections.Length > 0)
							{
								foreach (var section in sections)
								{
									var type = section.GetType();
									entries.Add(((Material)type.GetField("Material").GetValue(section), (int[])type.GetField("Triangles").GetValue(section)));
								}
							}
							else
							{
								entries.Add((part.Material, part.Triangles));
							}
						}
						var mesh = new Mesh { name = source.name, indexFormat = IndexFormat.UInt32 };
						resources.Add(source, (mesh, entries.Select(e => e.material).ToArray()));
						mesh.vertices = parts[0].Vertices;
						mesh.uv = parts[0].Uvs;
						mesh.subMeshCount = entries.Count;
						for (int j = 0; j < entries.Count; j++)
						{
							mesh.SetTriangles(entries[j].indices, j);
						}
						mesh.RecalculateNormals();
						mesh.RecalculateTangents();
						mesh.RecalculateBounds();
					}
					finally
					{
						foreach (var node in asset.GraphData.Nodes.Select(n => graph.GetExecutor(n.NodeId)).Where(n => n != null))
						{
							node.ReleaseOutputs();
						}
						DestroyImmediate(asset);
					}
				}
				scene = folder == null ? EditorSceneManager.NewPreviewScene() : EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
				var setup = (GameObject)PrefabUtility.InstantiatePrefab(Lighting, scene);
				setup.name = "Lighting";
				var roots = new Transform[Models.Count];
				for (int i = 0; i < objects.Count; i++)
				{
					if ((i & 127) == 0)
					{
						Check("Place instances", .66f + .32f * i / objects.Count);
						await Task.Yield();
					}
					var site = objects[i];
					var model = Models[site.id];
					if (!roots[site.id])
					{
						roots[site.id] = NewObject(model.name).transform;
					}
					var resource = resources[model];
					var instance = NewObject(model.name);
					instance.transform.SetParent(roots[site.id], false);
					instance.transform.SetPositionAndRotation(site.pos, Quaternion.Euler(0, site.yaw, 0));
					instance.transform.localScale = Vector3.one * site.scale;
					instance.AddComponent<MeshFilter>().sharedMesh = resource.mesh;
					var renderer = instance.AddComponent<MeshRenderer>();
					renderer.sharedMaterials = resource.materials;
					renderer.shadowCastingMode = ShadowCastingMode.TwoSided;
				}
				if (folder != null)
				{
					Check("Save scene", .99f);
					if (Directory.Exists(folder) || string.IsNullOrEmpty(AssetDatabase.CreateFolder("Assets", Path.GetFileName(folder))))
					{
						throw new IOException(folder);
					}
					foreach (var resource in resources.Values)
					{
						AssetDatabase.CreateAsset(resource.mesh, AssetDatabase.GenerateUniqueAssetPath(folder + "/" + resource.mesh.name + ".asset"));
					}
					if (!EditorSceneManager.SaveScene(scene, folder + "/Landscape.unity"))
					{
						throw new IOException("Could not save the generated scene.");
					}
				}
				done = true;
				return scene;
			}
			finally
			{
				if (!done)
				{
					if (scene.IsValid() && folder == null)
					{
						EditorSceneManager.ClosePreviewScene(scene);
					}
					else if (scene.IsValid())
					{
						EditorSceneManager.CloseScene(scene, true);
					}
					foreach (var resource in resources.Values)
					{
						if (!AssetDatabase.Contains(resource.mesh))
						{
							Object.DestroyImmediate(resource.mesh);
						}
					}
				}
			}

			GameObject NewObject(string label)
			{
				var go = new GameObject(label) { layer = Layer };
				SceneManager.MoveGameObjectToScene(go, scene);
				return go;
			}

			void Check(string step, float progress)
			{
				ct.ThrowIfCancellationRequested();
				if (folder != null && EditorUtility.DisplayCancelableProgressBar(name, step, progress))
				{
					throw new OperationCanceledException();
				}
			}
		}
	}
}

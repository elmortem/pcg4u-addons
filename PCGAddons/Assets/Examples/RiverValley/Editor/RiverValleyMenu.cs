using System.Linq;
using PCG.Editors;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PCG.Geometry.Examples
{
	public static class RiverValleyMenu
	{
		[MenuItem("Tools/PCG/Examples/Mill Crossing")]
		public static void Mill()
		{
			Open("Mill Crossing");
		}

		[MenuItem("Tools/PCG/Examples/Pine Inlet")]
		public static void Inlet()
		{
			Open("Pine Inlet");
		}

		private static void Open(string name)
		{
			if (EditorApplication.isPlayingOrWillChangePlaymode)
			{
				return;
			}
			string path = "Assets/Examples/RiverValley/" + name + ".unity";
			var scene = SceneManager.GetSceneByPath(path);
			if (!scene.isLoaded || SceneManager.sceneCount != 1)
			{
				if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
				{
					return;
				}
				scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
			}
			var roots = scene.GetRootGameObjects();
			var host = roots.Select(o => o.GetComponent<PcgComponent>()).Single(o => o);
			var camera = roots.Select(o => o.GetComponentInChildren<Camera>()).First(o => o);
			if (SceneView.lastActiveSceneView)
			{
				var view = SceneView.lastActiveSceneView;
				view.orthographic = false;
				view.LookAtDirect(camera.transform.position + camera.transform.forward * 22, camera.transform.rotation, 11);
			}
			Selection.activeGameObject = host.gameObject;
			PcgGraphEditorWindow.Open(host);
		}
	}
}

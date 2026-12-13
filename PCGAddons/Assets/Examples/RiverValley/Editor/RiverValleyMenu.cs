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

		[MenuItem("Tools/PCG/Examples/Meridian")]
		public static void City()
		{
			Open("Meridian", "Meridian", 220);
		}

		[MenuItem("Tools/PCG/Examples/Oxbow")]
		public static void Oxbow()
		{
			Open("Oxbow", "Oxbow", 28);
		}

		[MenuItem("Tools/PCG/Examples/Spline Road")]
		public static void Road()
		{
			Open("Spline Road", "SplineRoad", 25);
		}

		private static void Open(string name, string folder = "RiverValley", float focus = 22)
		{
			if (EditorApplication.isPlayingOrWillChangePlaymode)
			{
				return;
			}
			string path = "Assets/Examples/" + folder + "/" + name + ".unity";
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
				view.LookAtDirect(camera.transform.position + camera.transform.forward * focus, camera.transform.rotation, focus * .5f);
			}
			Selection.activeGameObject = host.gameObject;
			PcgGraphEditorWindow.Open(host);
		}
	}
}

using PCG.Editors;
using UnityEditor;
using UnityEngine;

namespace PCG.Geometry
{
	[CustomPcgNodeRenderer(typeof(CheckSurfaceSeamNodeExecutor))]
	public sealed class CheckSurfaceSeamNodeRenderer : PcgNodeRenderer
	{
		public override void DrawExtras()
		{
			var worst = ((CheckSurfaceSeamNodeExecutor)Node).Worst;
			var view = SceneView.lastActiveSceneView;
			using (new EditorGUI.DisabledScope(!worst.HasValue || view == null))
			{
				if (GUILayout.Button("Frame Worst Section"))
				{
					view.Frame(worst.Value, false);
				}
			}
		}
	}
}

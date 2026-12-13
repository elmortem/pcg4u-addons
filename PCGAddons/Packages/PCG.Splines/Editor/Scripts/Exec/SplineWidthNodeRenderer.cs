using PCG.Editors;
using UnityEditor;

namespace PCG.Splines
{
	[CustomPcgNodeRenderer(typeof(SplineWidthNodeExecutor))]
	public sealed class SplineWidthNodeRenderer : PcgNodeRenderer
	{
		public override void DrawExtras()
		{
			var executor = (SplineWidthNodeExecutor)Node;
			if (!executor.IsEmpty && executor.PreviewCount > 1)
			{
				EditorGUI.BeginChangeCheck();
				executor.PreviewRow = EditorGUILayout.IntSlider("Preview row", executor.PreviewRow, 0, executor.PreviewCount - 1);
				if (EditorGUI.EndChangeCheck())
				{
					SceneView.RepaintAll();
				}
			}
		}
	}
}

using PCG.Editors;
using UnityEditor;

namespace PCG.Splines
{
	[CustomPcgNodeRenderer(typeof(MarkPathIntervalsNodeExecutor))]
	public sealed class MarkPathIntervalsNodeRenderer : PcgNodeRenderer
	{
		public override void DrawExtras()
		{
			var executor = (MarkPathIntervalsNodeExecutor)Node;
			if (executor.IsEmpty)
			{
				return;
			}
			EditorGUI.BeginChangeCheck();
			using (new EditorGUI.DisabledScope(executor.StartTime == executor.EndTime))
			{
				executor.PreviewTime = EditorGUILayout.Slider("Time (s)", executor.PreviewTime, executor.StartTime, executor.EndTime);
			}
			if (EditorGUI.EndChangeCheck())
			{
				SceneView.RepaintAll();
			}
			var table = executor.Segments.Value;
			int count = 0;
			for (int i = 0; i < table.Count; i++)
			{
				if (executor.IsActive(i) && ++count <= 3)
				{
					EditorGUILayout.LabelField(table.GetManaged<string>("path", i), $"Segment {table.Get<int>("segment", i)}");
				}
			}
			if (count > 3)
			{
				EditorGUILayout.LabelField($"+ {count - 3} more active paths");
			}
		}
	}
}

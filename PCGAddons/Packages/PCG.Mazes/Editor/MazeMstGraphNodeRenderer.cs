using PCG.Editors;
using UnityEditor;
using UnityEngine;

namespace PCG.Mazes
{
	[CustomPcgNodeRenderer(typeof(MazeMstGraphNodeExecutor))]
	public sealed class MazeMstGraphNodeRenderer : PcgNodeRenderer
	{
		public override void DrawExtras()
		{
			var executor = (MazeMstGraphNodeExecutor)Node;
			var owner = executor.Graph.SerializationTarget;
			using var disabled = new EditorGUI.DisabledScope(!owner || executor.GetInputPort(nameof(MazeMstGraphNode.Seed)).IsConnected);
			if (GUILayout.Button("New Seed"))
			{
				Undo.RegisterCompleteObjectUndo(owner, "New Maze Seed");
				executor.Data.Seed = UnityEngine.Random.Range(1, int.MaxValue);
				EditorUtility.SetDirty(owner);
				executor.OnParametersChanged();
			}
		}
	}
}

using PCG.Editors;
using UnityEngine;

namespace PCG.Grammar.Editors
{
	[CustomPcgNodeRenderer(typeof(PrintGrammarNodeExecutor))]
	public sealed class PrintGrammarNodeRenderer : PcgNodeRenderer
	{
		public override void DrawExtras()
		{
			var executor = (PrintGrammarNodeExecutor)Node;
			if (!executor.HasNodeInfo)
			{
				return;
			}

			Color previous = GUI.color;
			try
			{
				GUI.color = executor.HasErrors ? new Color(1f, 0.4f, 0.4f) : Color.yellow;
				GUILayout.Label(executor.NodeInfo);
			}
			finally
			{
				GUI.color = previous;
			}
		}
	}
}

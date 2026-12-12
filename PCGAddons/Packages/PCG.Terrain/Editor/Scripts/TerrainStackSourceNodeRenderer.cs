using System;
using PCG.Editors;
using UnityEditor;
using UnityEngine;

namespace PCG.Terrain
{
	[CustomPcgNodeRenderer(typeof(TerrainStackSourceNodeExecutor))]
	public sealed class TerrainStackSourceNodeRenderer : PcgNodeRenderer
	{
		public override void DrawExtras()
		{
			var executor = (TerrainStackSourceNodeExecutor)Node;
			using (new EditorGUI.DisabledScope(!executor.CanApplyHeights || !executor.IsComputed))
			{
				if (GUILayout.Button("Apply Heights"))
				{
					try
					{
						var dirty = executor.ApplyHeights();
						string status = dirty.width == 0 ? "No height changes." : $"Applied heights at {dirty}.";
						Debug.Log(status, executor.Data.HeightOutput);
					}
					catch (ArgumentException error)
					{
						Debug.LogError(error.Message, executor.Data.HeightOutput);
					}
					catch (InvalidOperationException error)
					{
						Debug.LogError(error.Message, executor.Data.HeightOutput);
					}
				}
			}
		}
	}
}
